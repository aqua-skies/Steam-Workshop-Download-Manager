# DL-9 设计文档：测试 temp 注入化（沙箱 ACL 假红门根除）

> 生成：2026-10-10 23:40 · 作者：dlk-dl9-temppath（DL-9 实现 subagent）· 上级：dl-kernel-lead
> 依据：dl-kernel.md §8 DL-9 行（验收判据：不设 TMP 环境变量时测试在沙箱驱动进程下全绿，或显式标注环境门）
> captain 批准令（22:38）：与 sysfeat B4 同根因族的系统性解决；基线=pass=114 fail=0（dlk_dl2_v5_out.txt）
> 作用域：仅 6 个测试文件 + 1 个新建 TempRoot 测试支持类；零产品码（src/Swdm2.Downloads 一行不碰）

---

## 1. 背景与根因链

**根因族**：沙箱驱动进程对 `%LOCALAPPDATA%\Temp` 只有受限写 ACL。测试写 `Path.GetTempPath()`（=系统 temp）的文件/目录时，
产品码 `SteamKitCdnProvider.CreateDirectory` / `FileStream` / `WriteAllBytes` 等抛 `UnauthorizedAccessException`（UA 假红），
`HttpDirectProvider` catch 包成 `SteamError.Network` → provider 返 false → 测试断言炸。历史实证：dlk-transfer 沙箱基线
74/10=9×UA+1×断言级联，10 失败↔10 个写 temp 测试方法 1:1 映射，19 个非 temp 方法全过（误差=0）。

**治标 vs 治本**：TMP/TEMP 工作区化（`swdm2/.dtmp`）可规避（dlk_clean_out.txt 84/0/0 双证），但每次手动设 env=治标；
DL-9=治本=**测试侧注入可写基目录**，让测试产物落在沙箱驱动进程必然可写的位置，与系统 temp 彻底解耦。

## 2. 注入策略：TempRoot 共享 helper + 基目录默认值演进

**新建文件**：`tests/Swdm2.Downloads.Tests/TempRoot.cs`（唯一允许的新增文件，测试支持类）。

### 2.1 基目录默认值演进（v0 → v1）

| 版本 | 基目录 | 语义 |
|---|---|---|
| v0（现状） | `Path.GetTempPath()` | 系统 temp=%LOCALAPPDATA%\Temp → 沙箱 ACL 假红门根因 |
| v1（本任务） | 环境变量 `SWDM_DL_TEST_TEMP_ROOT` 覆盖；缺省=`Path.Combine(AppContext.BaseDirectory, "dltmp")` | 驱动进程自身输出目录（bin/Debug/net8.0/dltmp）=进程必然可写；env 覆盖保留兼容/调试口（如强制回系统 temp 复现旧行为） |

**为何 AppContext.BaseDirectory 可写**：驱动（DownloadsTestsDriver）是 SP-3 反射驱动模式（Program.cs:12-74 顺序执行全部
Fact/Theory+InlineData 展开），测试程序集与驱动同输出目录（csproj ProjectReference 直传），驱动进程对自己的 bin 目录
有完全写权限（否则连 testhost/xunit 自身日志都写不了）。bin 在重建时被清=测试碎片自动回收，无 temp 垃圾沉淀。

### 2.2 TempRoot 契约（API）

```csharp
public static class TempRoot
{
    public static string Root { get; }        // 基目录（已 Directory.CreateDirectory 保证存在；env 覆盖优先）
    public static string NewDir(string prefix);        // 基目录下唯一子目录（prefix+GUID[..8]），创建并返回全路径
    public static string NewFilePath(string prefix, string name); // = Path.Combine(NewDir(prefix), name)
}
```

- 命名空间 `Swdm2.Downloads.Tests`（父命名空间，6 个子命名空间文件零 using 直接解析，零 csproj 改动——SDK 工程自动含 .cs）。
- `Directory.CreateDirectory` 幂等=并行/重复调用安全（驱动虽为顺序执行，xunit 独立运行时亦安全）。
- 保留原 GUID 隔离语义：子目录/文件名=原 prefix+GUID[..8]，跨测试类零冲突。
- **不改任何清理语义**：原测试不在系统 temp 清垃圾，现在 bin/dltmp 同样不清（重建自动回收），行为对齐。

## 3. 改造点逐文件清单（10 调用点 + 1 文档腐 + 1 门控测试）

全局扫描证据（findstr /S GetTempPath，tests\Swdm2.Downloads.Tests）=恰好 10 处，全部在作用域 6 文件内；
域内其他测试文件（含 RouterFallbackOnlineIntegrationTests）零 temp 依赖。

### 3.1 tests/Swdm2.Downloads.Tests/Disk/SparseAllocatorTests.cs（2 点 + 1 门控测试）
- L16-17 `TempDir()`：`Path.Combine(Path.GetTempPath(), "swdm-d46-"+guid)` → `TempRoot.NewDir("swdm-d46-")`
  （调用点 L23/60/76/106 的 `Directory.CreateDirectory(dir)` 幂等保留，最小 diff）
- L95 `probe.SupportsSparseFiles(Path.GetTempPath())` → `probe.SupportsSparseFiles(TempRoot.Root)`
  （真卷探测改测实际基目录；原测试本就是环境容忍标注非硬断言，NTFS/非 NTFS 均过）
- **新增门控测试 1 个**（DL-9 判据的直接证据，114→115）：
  `TempRoot_Base_Dir_Writable_And_Not_System_Temp`：断言 Root≠GetTempPath()+NewDir 写文件回读可写性实证。

### 3.2 tests/Swdm2.Downloads.Tests/Limiter/SpeedLimiterTests.cs（2 点）
- L86 `dest`（Kestrel HTTP 限速点）：→ `Path.Combine(TempRoot.NewDir("swdm-d47-"), "mid.bin")`
- L126 `dir`（chunk 调度点，产品 SteamKitCdnProvider.CreateDirectory 的 UA 原爆点）：→ `TempRoot.NewDir("swdm-d47-chunk-")`

### 3.3 tests/Swdm2.Downloads.Tests/Segments/HttpSegmentKestrelTests.cs（2 点）
- L153-154 `TempPath(name)`：→ `Path.Combine(TempRoot.NewDir("swdm-d45-"), name)`
- L170（ResumeStoreAndPlannerTests）`dir`：→ `TempRoot.NewDir("swdm-d45-rs-")`（调用点 L171 CreateDirectory 幂等保留）

### 3.4 tests/Swdm2.Downloads.Tests/Segments/Dl1HardKillAndChecksumTests.cs（2 点）
- L268-269 `TempPath(name)`：→ `Path.Combine(TempRoot.NewDir("swdm-dl1-"), name)`
- L194（Integrity_Verify_Branches Theory×6）`dir`：→ `TempRoot.NewDir("swdm-dl1-intg-")`（+scenario 后缀并入 GUID 段保留）

### 3.5 tests/Swdm2.Downloads.Tests/Providers/DownloadProviderRouterTests.cs（1 点 + 1 文档腐）
- L30 `Entry()` DestinationDirectory：`Path.Combine(Path.GetTempPath(), "swdm-d44-"+guid)` → `Path.Combine(TempRoot.Root, "swdm-d44-"+guid)`
  （原语义=仅组路径不建目录，产品侧按需建；Root 已保证父存在，对齐）
- **L119 文档腐清理**（dl-kernel §3.3/§5.3 已记录）：摘要注释「不路由类（Cancelled/InvalidConfiguration/NotFound/RateLimited)」中
  `/RateLimited` 删除——事实=RateLimited ∈ RouteToFallback（L86 的 InlineData 即含 RateLimited 回退用例；dl-kernel.md:65-66 实测增补记录）。
  仅改注释文字，测试体零动。

### 3.6 tests/Swdm2.Downloads.Tests/Queue/DownloadSchedulerRetryTests.cs（1 点）
- L22 `CreateTask()` DestinationDirectory：→ `Path.Combine(TempRoot.Root, "swdm-d21-"+guid)`（同 3.5 语义）

### 3.7 保留项（显式不动）
- `ThrowingProvider`（L162-168）`UnauthorizedAccessException("模拟 ACL 拒绝")`=**模拟异常语义保留**（t70 逃逸异常守护测试，与物理 temp 无关）。
- RouterFallbackOnlineIntegrationTests 的 `[ONLINE-ACL-FAIL]` 环境门=网络环境门（非 temp 依赖），不在本任务 6 文件作用域，终门按既有环境门语义跑。

## 4. 不变量

1. **产品行为零变**：src/Swdm2.Downloads 一行不改；产品侧 DestinationDirectory/task 注入路径语义完全不动（测试只换"测试自己写文件的位置"）。
2. **默认 GetTempPath 兼容**（测试侧口径）：env `SWDM_DL_TEST_TEMP_ROOT=%LOCALAPPDATA%\Temp`（或任意路径）可复现 v0 系统旧行为=调试/复现通道保留。
3. **测试语义零回归**：GUID 隔离、prefix 命名、无清理策略、断言内容、Theory 展开计数全部不变；唯一行为变化=写盘位置。
4. **计数诚实**：pass 口径=驱动报告的 Fact+Theory+InlineData 展开计数；预期 114→115（+1 门控测试， captain 许可 0~+2 区间内）。
5. **顺序构建纪律**：每文件编辑后立即 `dotnet build tests\Swdm2.Downloads.Tests\... -warnaserror` 0 警告 0 错误才继续（串行锁 `.buildtmp`，禁 --no-build）。

## 5. 验收判据（终门）

- **不设 TMP/TEMP**（不 mkdir .dtmp、不设 env）直接跑 `dotnet run --project tests/DownloadsTestsDriver`：
  `pass=114~116 fail=0` 且输出全文**零 UnauthorizedAccessException**（含堆栈/消息扫描）。
- 基线对比门（序列 2）：TMP 化 .dtmp 复跑=pass=114 fail=0（对齐 dlk_dl2_v5_out.txt 口径，证明改造前环境不变）。
- 剩余环境门标注：若 ONLINE-ACL 等网络门有触发=按既有诚实降级语义显式标注（预计不触发，其非 temp 依赖）。
- 证据文件全部 `dlk_dl9_` 前缀：dlk_dl9_base.txt（基线）/dlk_dl9_b<N>.txt（逐步构建）/dlk_dl9_out.txt（终门）。

## 6. 回滚策略

- 单文件级回滚：`git checkout -- <测试文件>`（本任务全部改动在 6 个测试文件+1 新建文件，git 未 commit，captain 统一窗口；回滚=删 TempRoot.cs+还原 6 文件）。
- 全量回滚=一次 `git checkout` 6 文件+rmdir TempRoot.cs，树即回 DL-2 终态（114/0，TMP 化基线），无任何产品侧后遗症（零 src 接触）。
- 中断保护（P0 纪律）：任何中断点树必须 0-0 可编译；半成品停盘=先注释未完成引用+构建验证再退。

## 7. 执行序列与证据

0. 自检循环（960s 后台 sleep job，唤醒即声明存活+进度，全程）
1. 本设计文档落盘（本文档）
2. 基线复跑门：TMP 化 .dtmp 跑驱动→`dlk_dl9_base.txt`（必须 114/0）
3. 逐文件改造（TempRoot.cs 先行→每文件编辑后立即构建 0-0 落 `dlk_dl9_b<N>.txt`）
4. 终门：不设 TMP/TEMP 跑驱动→`dlk_dl9_out.txt`（pass=114~116 fail=0 且零 UA）
5. 交付回执：改造点+终门原文+证据路径+剩余环境门标注+消费面（无）→发 dl-kernel-lead
