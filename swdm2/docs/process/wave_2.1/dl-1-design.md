# DL-1（P0）·硬 kill 续传漂移修复 + final checksum ·设计说明

> 2026-10-09 · dlk-dl1-fix（直属 dl-kernel-lead）· DEV_PLAN_2.1 v1.1 波次 1 · 只写不 commit
> 范围：`src/Swdm2.Downloads/Segments/`（SegmentModels/ResumeStore/SegmentPlanner/HttpSegmentDownloader）+ `src/Swdm2.Downloads/Disk/`（SparseFileAllocator/VolumeCapabilityProbe/OffsetFileWriter）+ 对应测试
> 锚点文件：接手报告 `takeover_2.1/dl-kernel.md`（DL-1）；PCL2 范本 `takeover_2.1/dlk_pcl2_ref.md` §1.3/§5（整文件 SHA+size+ContentLength 预检+合并后校验+失败重试≤3 后删文件禁源重下）；避开反面教材=新任务清空缓存目录（§1.2/§6.2）

## 1. 根因（静态确证，file:line 实证）

### 1.1 时序漂移
`HttpSegmentDownloader` 的 worker 循环（HttpSegmentDownloader.cs:117-133）对每个段执行：

```
DownloadSegmentAsync(writer, …)  → WriteAtAsync（字节进 FileStream 托管缓冲）
planner.Complete(seg)            → 内存里标记段 Done
PersistAsync(dest, …)            → JsonResumeStore.SaveAsync 把段表（含 Done）原子写入 .download
```

三步之间**没有任何 flush**。字节的实际落盘点只有一个：全部段完成后 `writer.CompleteAsync`（L157 → OffsetFileWriter.CompleteAsync 的 `_file.FlushAsync`）。

### 1.2 缓冲/落盘的不对称（kill 时的分裂）
- `OffsetFileWriter`（Disk/OffsetFileWriter.cs:36-37）= `FileMode.OpenOrCreate` 的 FileStream，`bufferSize: 64*1024`。`WriteAtAsync`（L41-54）只 `WriteAsync`，数据停留在 .NET 托管缓冲。硬 kill（进程被杀）时 finalizer/Dispose 不保证运行，**未 flush 的缓冲字节全部丢失**（FileStream 析构不刷新写缓冲——这是 .NET 文档化行为）。
- `JsonResumeStore.SaveAsync`（ResumeStore.cs:45-55）：`await using` 的 FileStream(4096) 在 using 块结束时 DisposeAsync 即 flush，随后 `File.Move(tmp, path, overwrite:true)` **原子**覆盖。因此 `.download` 元数据**必然落盘**。

**分裂点**：每段完成后「Done 标记已落盘 / 段字节未落盘」同时成立，窗口=该段 PersistAsync 之后到全局 CompleteAsync 之间任何硬 kill。

### 1.3 续传跳过 → 零填充空洞
续传路径（HttpSegmentDownloader.cs:73-87）：`Load` 得到元数据 → `doneSegments`（Done 段）→ 放行门是 `fi.Length == meta.FileLength || fi.Length == total`（L84）。
但分配器 `SparseFileAllocator.AllocateForDownloadAsync`（SparseFileAllocator.cs:90）在下载起始就 `SetLength(total)`，逻辑长度**永远等于 total**——该检查对"字节是否真的在盘上"零判别力。于是已标 Done 的段被跳过（L99-108），其区域保持 SetLength 产生的零填充（NTFS 稀疏洞或 exFAT 预分配零）→ **最终文件含零填充空洞**。

### 1.4 无 final checksum
全流程唯一的内容校验是段起点 OverlapBytes=16B 比对（DownloadSegmentAsync 的拼接点校验，HttpSegmentDownloader.cs:276-286），只覆盖段边界 16 字节，且新写段才触发（续传跳过的 Done 段完全不读）。**空洞文件最终以 `Result.Ok(total)` 交付**。

### 1.5 现有测试为何测不到
`Kestrel_Kill_Then_Resume_Succeeds_Join_Verified`（HttpSegmentKestrelTests.cs:99）用的是 `cts.Cancel()` **软取消**：catch 块（HttpSegmentDownloader.cs:140-145）PersistAsync 后正常返回，`await using writer` 正常 DisposeAsync → **缓冲被 flush** → 下次续传数据其实在盘上。软取消路径天然不触发漂移；只有进程级硬 kill 才会。这正是 B 级风险假设的实证。

## 2. 选定修法（双管齐下）

### 2.1 (a) 段完成 flush 语义（根因消除）
- `IOffsetFileWriter` 新增 `Task FlushAsync(CancellationToken)`；`OffsetFileWriter.FlushAsync` 在 `_writeGate` 内调 `_file.FlushAsync(ct)`（FileStream.FlushAsync = Flush(flushToDisk:true)：清托管缓冲 + FlushFileBuffers 到磁盘）。
- worker 循环改为：`DownloadSegmentAsync → await writer.FlushAsync(ct) → planner.Complete(seg) → PersistAsync`。
- **顺序不变量**：`.download` 出现 Done 标记 ⇒ 该段字节已落盘。Done 持久化点（PersistAsync 的 SaveAsync）严格晚于该段 Flush。
- 并发正确性：FlushAsync 与 WriteAtAsync 共用 `_writeGate` 串行化。Worker A 的 Flush 顺带把 Worker B 已写但未 flush 的字节冲盘，只会让字节**更早**落盘，不破坏任何段"先 flush 后标 Done"的顺序（字节提前落盘无害；Done 标记不可能早于自己的 Flush）。
- 性能：每段完成一次 FlushFileBuffers syscall。段数 = `min(maxParallel, ceil(total/1MB))` + in-half 分裂（≥1MB 段量级），对正常下载开销可忽略；对小文件高频段至多多几十次 syscall，实测无感（本测 512KB/128KB×4 段场景全过）。
- 读语义不变性：`ReadAtAsync`（重叠比对读）在 FileStream 同句柄上先 flush 写缓冲再读，OffsetFileWriter 现有实现即满足，FlushAsync 引入不改变其行为。

### 2.2 (b) final checksum（兜底防线，PCL2 范本落地）
新增域内组件 `DownloadIntegrity`（Segments/DownloadIntegrity.cs），在分段全部完成、`writer.CompleteAsync` 之后、`_store.Delete` 之前执行：

1. **size 校验**（PCL2 §1.3 ①响应头 ContentLength 预检的同构物）：`new FileInfo(dest).Length == probe.TotalBytes`。
2. **段字节范围核算**：Done 段按 Start 排序后并集须**恰好**覆盖 `[0, total)`（无重叠、无缝隙、起点=0、终点=total）。这是"拼接完整性"的代数核算（拼接仅段起点 16B 的弱点被消除）。
3. **零填充空洞探测**：逐段顺序读 64KB 块，检测**整段全零**。SetLength 空洞的特征就是整段零；真实压缩包/媒体/文本数据出现整 1MB 全零的概率≈0。**诚实标注：这是启发式特征检测，不是密码学证明**——极端情况下服务器内容本身整段为零会被误判，但该内容重试会再取，代价可接受。
4. **显式哈希源 SHA256**：`HttpDownloadRequest` 新增可选 `ExpectedSha256`（来源=清单/发布物显式哈希；SWDM 直链目前**无**服务端哈希源——ETag 非内容哈希且服务器未必提供——故默认 null = 前三项校验；有来源时上 SHA256 整文件比对，即 PCL2 整文件 SHA 的移植）。

**失败处理（PCL2 §1.3 范本）**：校验失败 → 返回 `SteamError.InvalidChecksum`（Core 域既有枚举，D4.3 chunk 校验同款语义，**无需改 Core**）→ 外层 attempt 循环 `做 purge（删产物文件 + .download 续存，强制下次全量重下）` → 重试整段下载 **≤3 次**（`IntegrityRetryLimit`，对齐 PCL2"合并重试 ≤3 次"）；耗尽仍失败 → `Fail(InvalidChecksum)`。
- **避开 PCL2 反面教材**：绝不清空缓存目录；purge 只删当前任务的产物与续存，其他任务的 ResumeStore 状态不受影响（ResumeStore 雏形方向正确，DL-1 保持并强化）。
- **"禁源重下"的跨域边界**：PCL2 的"禁源"是任务级熔断（属 DL-2/G5 调度器域）。本次只做"删文件重下"；禁源注册表为**遗留上升项**（见 §5）。
- 重试只针对 `InvalidChecksum`；`Cancelled/Timeout/Network` 直接返回，不重试（语义不混淆）。
- 单流回退路径（DownloadSingleStreamAsync）本不加整文件校验：单流无续存跳过、无段拼接，空洞向量不存在；仅补显式 `FlushAsync`（确定性落盘）。这是**判定范围内的最小实现**，非遗漏。

### 2.3 (c) ResumeStore.Delete 残留逃逸点（顺手收，≤5 行）
`JsonResumeStore.Delete`（ResumeStore.cs:57-61）无 try：调用点（HttpSegmentDownloader L158 完成、L239 单流、以及 purge 路径）在文件被占用/权限不足时会抛 IOException 逃逸，污染上层（如整任务因"删不了续存"而失败）。最小包缠：try/catch，失败留 `Debug.WriteLine` 可观测痕迹后吞下（残留 `.download` 下次会被 SaveAsync 原子覆盖/重判，非致命）。**不静默吞**：有注释+诊断输出说明吞的理由与后果。

### 2.4 诊断与纪律对齐
- `PersistAsync` 既有 `catch { /* 续存失败不杀下载 */ }`（L308-309）为**既有设计**（续存写失败=重试即重下该段，不杀下载），有注释；DL-1 保持不动（改它会改变下载失败语义，超本任务范围），仅在此记录。
- 校验失败原因通过 `IntegrityCheck(Ok, Failure)` record 显式返回，`DownloadSegmentedAsync` 在返回前 `Debug.WriteLine` 输出 Failure（可观测，不静默）。

## 3. 备选方案评述（为何没选）

| 备选 | 评述 |
|---|---|
| **每次 WriteAtAsync 都 flush** | 每次写 syscall+FlushFileBuffers，对 64KB 级写粒度是 10× 级 IO 放大；段级 flush（2.1）以段（≥1MB）为粒度，同样的不变量、1/N 的开销。**否** |
| **只在 PersistAsync 内 flush**（元数据写盘前一次） | 语义等价可行，但 PersistAsync 签名需引入 writer，且 catch(OCE) 路径也调 PersistAsync 会多做一次 flush；worker 内段级 flush 更直接、职责单一。**否** |
| **续传时对 Done 段做重复内容校验**（每段回读+起点 16B 扩展到整段比对或强哈希） | 续传重读全文件 IO 等价于 final checksum，但只对 Done 段做、放过新写段，覆盖面反而更小；且段起点 16B 要扩展需存每段指纹（元数据膨胀）。**否**——final checksum 一次性全覆盖更优 |
| **full-page/durability 强保证（写穿+fsync 每段）** | FlushAsync 已含 FlushFileBuffers（OS 缓存一并冲盘）。进一步保证（掉电容级）需要 WriteThrough 选项，对下载场景过度（PCL2 也只在合并后校验）。**否** |
| **PCL2 式"合并后校验失败→禁源注册表"** | 禁源是任务级熔断（跨任务共享状态），属 DL-2/G5 调度器域，本任务范围不含。**上升项**，见 §5 |
| **清缓存目录式兜底**（PCL2 反面教材） | 跨次续传必丢，直接违背 SWDM ResumeStore 方向。**坚决否** |

## 4. 改动清单（file:line 前后）

| 文件 | 改动 |
|---|---|
| `Disk/OffsetFileWriter.cs` | `IOffsetFileWriter` +`FlushAsync(ct)`；`OffsetFileWriter.FlushAsync` 实现（gate 内 `_file.FlushAsync`） |
| `Segments/SegmentModels.cs` | `HttpDownloadRequest` 末尾加可选 `string? ExpectedSha256 = null`（positional 调用全兼容） |
| `Segments/DownloadIntegrity.cs`（新） | `IntegrityCheck` record + `VerifyAsync(dest, totalBytes, segments, expectedSha256, ct)`：size/范围核算/零洞/SHA256 四检 |
| `Segments/HttpSegmentDownloader.cs` | (a) worker 循环 Complete 前插 `writer.FlushAsync(ct)`；(b) 主体提取 `DownloadSegmentedAsync`，尾部跑 `DownloadIntegrity.VerifyAsync`，失败 `Fail(InvalidChecksum)`+Debug 输出；外层 `DownloadAsync` attempt≤3 循环 + `PurgeArtifact`；新增 `WriterFactory`/`MinSegmentBytes` 测试 seam；单流路径补显式 flush |
| `Segments/ResumeStore.cs` | `Delete` try 包缠（c，≤5 行） |
| `tests/…/Segments/Dl1HardKillAndChecksumTests.cs`（新） | 5 组测试（§6） |

## 5. 遗留/上升 captain 项
1. **禁源注册表**（校验失败重试耗尽后的任务级熔断）=跨任务共享状态，属调度器域（DL-2/G5），本次只到"删文件重下+InvalidChecksum"。
2. **PersistAsync 的 `catch{}`**（续存写失败吞异常）为既有设计，语义=续存失败不杀下载，DL-1 未动；如需错误可观测化（事件总线/日志）是单独增强项。
3. **下载完成后的产物扫描门（D10）**与 final checksum 的衔接（校验通过才允许入库扫描）=下游域职责，本次 checksum 已先于 `_store.Delete`，衔接面就绪。
4.真进程级 kill 场景（`DownloadsTestsDriver` 外挂子进程）未做：本设计以确定性时序模拟（BufferedKillWriter 丢弃 flush 前缓冲）等价覆盖硬 kill 语义（kill 窗内"Done 已落盘/字节未落盘"状态被精确复现，而 kill 的其余效应——元数据留存、无 Dispose——均由该模型覆盖）；真进程 kill 留作加分项未实施，沙箱环境不做不影响判据。

## 6. 新增测试（tests/Swdm2.Downloads.Tests/Segments/Dl1HardKillAndChecksumTests.cs）
1. `HardKill_Buffer_Loss_Then_Resume_No_Zero_Hole`——确定性硬 kill 模拟：`BufferedKillWriter`（注入 WriterFactory，模拟 FileStream 缓冲：Flush 前字节只在内存，DisposeAsync 丢弃未 flush 缓冲=kill）+ ct 取消 + 小段（MinSegmentBytes seam）→ 断言 Cancelled、`.download` 存在（kill 窗成立）、续传 Ok、字节逐字节正确、无全零段。
2. `Corrupt_Zero_Hole_Detected_And_Redownloaded`——手工构造"全段 Done + 文件中段全零"→ DownloadAsync 内部 checksum 失败→purge→重下→Ok+字节正确+`.download` 清除。
3. `Final_Checksum_Sha256_Match_And_Mismatch`——正确 SHA→Ok；错误 SHA→3 次重试耗尽→`Fail(InvalidChecksum)`+产物被删。
4. `Integrity_Verify_*`（Theory，6 例）——`DownloadIntegrity.VerifyAsync` 纯单元：覆盖通过/段表缺口/size 不符/中段全零/SHA 不符/SHA 正确。
5. `ResumeStore_Delete_Failure_Does_Not_Throw`——独占句柄占住 `.download` → Delete 不抛。

**证据基线**：改前 `dotnet run --project tests/DownloadsTestsDriver` = `pass=84 fail=0 skip=0`（dlk_dl1_base.txt，69342ms）；
**改后实测**：`pass=94 fail=0 skip=0`（dlk_dl1_out.txt，28548ms；84+10=94：T1/T2/T3 各 1 Fact + T4 Theory×6 + T5 1 Fact）。
.dtmp 证据：8242→8262 条目增长（TMP 环境继承证实；工作区文件=dlk_dl1_dtmp.txt）。

## 7. 实测过程与两个陷阱（供后继者）

1. **同进程共享违例（已修复）**：首版把 `DownloadIntegrity.VerifyAsync` 放在 `writer`（FileShare.None 句柄）**释放之前**调用——校验的只读 FileStream 与写句柄冲突，Windows 文案泛称"being used by another process"，6 个涉及"分段下载完成→校验"的测试（既有 3 + 新建 3）确定性失败；单流回退路径不校验故通过。修复=把 worker 阶段包进 `try/finally`（finally 内 `await writer.DisposeAsync()`），校验移到 finally 之后（见 HttpSegmentDownloader.DownloadSegmentedAsync 注释）。
2. **TestsDriver 的 `--no-build` 陷阱（沿用 core-lead 记录的同款）**：改完代码后若以 `dotnet run --project tests/DownloadsTestsDriver --no-build` 跑，驱动 bin 中的测试 dll 不刷新，会**沿用旧 dll 的失败**导致误判"修复无效"。正确口径=任务书规定的 `dotnet run --project tests/DownloadsTestsDriver`（不带 --no-build，全量重建）。独立进程完整复刻驱动反射循环的诊断（含全类型顺序+反射调用）以新 dll 跑出 94/0，证明测试与产品代码本身无问题。

