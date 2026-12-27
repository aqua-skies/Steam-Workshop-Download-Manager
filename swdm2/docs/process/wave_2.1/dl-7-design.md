# DL-7 + DL-8 设计文档（dl-kernel 域 · 错误语义精化 + 文档腐清零）

> 作者：dlk-dl7-errsem(6713d34e) · 上级=dl-kernel-lead · 2026-10-11 00:04
> 依据：dl-kernel.md §5.2(L2/L4)+§8(DL-7/DL-8 行）+§5.3(文档腐清单）
> 纪律前提：计划先行（本文=编码前详实设计）；每步编辑后立即构建 0-0;不 commit(captain 统一窗口）；证据前缀 `dlk_dl7_`;pwsh 原生捕获+工作目录写死。

---

## 1. 任务与作用域

**DL-7(错误语义精化，L2/L4)**
- L2:`DownloadScheduler` 执行器 catch(L130-134）转 Failed 但**丢弃异常文本**→保留 ex 类型+message 到诊断字段。
- L4:`HttpDirectProvider.cs:67-71` 把 ACL/IO 类异常一律标 `SteamError.Network`(∈`RouteToFallback`)→Router 会回退 steamcmd 对同一 ACL 路径必然再失败一次（消息失真+部署浪费）→按异常真实性质映射为本地/环境类（`InvalidConfiguration`),不再进回退链。
- 验收判据（dl-kernel.md §8 DL-7 行）：失败消息包含 ex 类型+message;ACL 类错误不再误标 Network;RouterTests 语义断言扩充（→本任务新建 `RouterErrorSemanticsTests.cs`,**不改** DL-9 地盘 `DownloadProviderRouterTests.cs`)。

**DL-8(文档腐 4 处，第 5 处 overlap=32 已由微修闭环）**
见 §6 逐处改前/改后。

**作用域（只允许写这些文件）**
- `src/Swdm2.Downloads/Queue/DownloadScheduler.cs`(L2)
- `src/Swdm2.Downloads/Providers/HttpDirectProvider.cs`(L4)
- 注释 4 处：`Queue/DownloadStateMachine.cs`、`Limiter/TokenBucketSpeedLimiter.cs`、`Providers/SteamCmdProvider.cs`(仅注释；SteamCmd L60 运行时消息串不改）
- 新建 `tests/Swdm2.Downloads.Tests/Providers/RouterErrorSemanticsTests.cs`
- 新建 `tests/Swdm2.Downloads.Tests/Queue/SchedulerErrorTextTests.cs`
- 证据 `swdm2/dlk_dl7_{base,b<N>,out}.txt`
- **禁碰**：DownloadProviderRouterTests.cs / DownloadSchedulerRetryTests.cs(DL-9 地盘）、Disk|Limiter|Segments 测试文件、DownloadOptions/Core Backoff、其他域。

---

## 2. L2 修法（DownloadScheduler 异常文本保留）

### 现状（`DownloadScheduler.cs:130-134`)
```csharp
catch (Exception)
{
    if (entry.State == DownloadState.Downloading)
        entry.TransitionTo(DownloadState.Failed);
}
```
状态不卡死（t70 治理已达成），但异常 `Type+Message` 被丢弃=诊断盲区。

### 修法
1. **可选构造参数**：ctor 增第四参 `IDownloadEventBus? bus = null`(默认 null)。
   - 兼容性：DL-2 时代既有 2 参（RetryTests 5 例、App 装配）与 3 参构造全部不受影响；null=沿用旧行为。
   - 与 DL-6 的关系：DL-6 的「调度器补发状态转移总线事件」是全域转移点补发；本任务**只**在失败 catch 路路发一条诊断消息（DL-7 验收要求），bus 参数即 DL-6 未来可复用的注入点，本任务不扩张到全部转移点（作用域纪律）。
2. **catch 保留文本**：
```csharp
catch (Exception ex)
{
    if (entry.State == DownloadState.Downloading)
        entry.TransitionTo(DownloadState.Failed);
    if (_bus is not null)
    {
        // 诊断字段（非状态变更）：异常类型+message 上总线；先转移后上报=状态恒定（即便总线调用故障，Failed 已落定）
        await _bus.ReportProgressAsync(
            entry.Task.Id, 0, entry.Task.TotalBytes,
            DownloadState.Failed, segments: null,
            message: $"下载失败：{ex.GetType().Name}：{ex.Message}",
            ct: default).ConfigureAwait(false);
    }
}
```
- 字段契约：`IDownloadEventBus.ReportProgressAsync(..., DownloadState? state, IReadOnlyList<int>? segments, string? message, ...)`;`ProgressSnapshot.Message` 注释=「附加消息（错误码/阶段提示）」,本用法在契约内。
- **OCE 路径不改**(L125-128）：取消是用户意图，非故障→Cancelled 且无诊断消息（设计有意，测试锁定）。
- 不变量守恒：状态机 8 态转移表零改；`Failed→Queued` 重试边不变；火忘 RunEntryAsync 的 finally(L136-140) 槽释放零改；**不吞异常铁律**：ex 本体经 bus message 显式传播（若总线调用本身抛异常，沿用 Router L91-95 同款无二包 try 的既有模式；DownloadEventBus.ReportProgressAsync 为 ConcurrentDictionary+Timer 纯内存操作，不抛）。

---

## 3. L4 修法（HttpDirectProvider ACL/IO 归类）

### 现状（`HttpDirectProvider.cs:67-71`)
```csharp
catch (Exception ex)
{
    LastError = new DownloadProviderException(SteamError.Network, "HTTP 直链异常", ex);
    return false;
}
```
ACL(`UnauthorizedAccessException`)/IO(`IOException` 族=DirectoryNotFound/PathTooLong/FileLoad 等）是**本地环境**故障：换 steamcmd 走同一 ACL 路径必再失败（dl-kernel L4)。

### 修法
```csharp
catch (Exception ex)
{
    // 本地环境类（ACL/IO）=换 provider 亦必失败：映射 InvalidConfiguration（不路由回退、不自动重试）
    var error = ex is IOException or UnauthorizedAccessException
        ? SteamError.InvalidConfiguration
        : SteamError.Network;
    LastError = new DownloadProviderException(error, $"HTTP 直链异常（{ex.GetType().Name}）：{ex.Message}", ex);
    return false;
}
```
- 语义证据链：`RouteToFallback`(Router L25-37) 不含 `InvalidConfiguration`(快速失败 L145-146);`DownloadRetryPolicy.AutoRetryableErrors`={Network,Timeout,RateLimited}(L36）不含它→**既不回退也不自动重试**，LastError 携真实原因。
- Core 枚举无 IO/ACL 专属码（`SteamError.cs` 14 成员已核）→复用 `InvalidConfiguration`(本地配置/环境类语义，与「无直链 URL」L42 同码族）。不改 Core（禁碰）。
- 消息：`"HTTP 直链异常"` → `"HTTP 直链异常（UnauthorizedAccessException）：模拟 ACL 拒绝"`=**ex 类型+message 双保留**；inner exception 三参 ctor 保留。
- 结果失败路径（L58-63 `$"HTTP 直链失败={result.Error}"`)不改：Result 显式语义已含错误码，无异常文本可保留。
- 边界守卫（测试锁定）：非 IO/ACL 异常（如 `InvalidOperationException`)**仍** Network=真网络故障回退链不受影响。

---

## 4. 消息字段选择（与消费面）

- 字段=`ProgressSnapshot.Message`(总线既有诊断通道，Router 「provider 已切换/执行异常/自动重试」同款）。
- 格式对齐 Router 逃逸异常消息（`$"{ex.GetType().Name}：{ex.Message}"`,Router L93/L128/L165 同型）→ UI 行级失败原因可见，跨 provider 一致。
- **sysfeat 消费面标注**：Message 字段契约（`string?`）不变，仅内容增广；sysfeat VM 订阅 `ProgressSnapshot` 的 Failed 行若对 Message 内容做字符串断言，需复核（本文标注，交付回执再跨域提示）。

---

## 5. 兼容性核查点（既有 114 测对 Failed/Message 的断言清单）

已核既有测试对 Message/Failed 的全部断言（来源=DL-2 v5 基线 114 测读取）：
- `DownloadProviderRouterTests.cs`(13 例，禁改）：消息断言=「provider 已切换」(L101)/error.ToString()(L102)/L156/L183「provider 回退执行异常」/L184「UnauthorizedAccessException」(Router 逃逸路径消息，**不经 HttpDirectProvider**)/L198「provider 执行异常」/自动重试「剩余 N 次」(L247-269/L303-304/L349-357)/L379「20000ms」。**零 assert 涉及「HTTP 直链异常」或 scheduler 总线消息**（HttpDirectProvider §5.4 整文件零测试；scheduler 无 _bus)。
- `DownloadSchedulerRetryTests.cs`(5 例，禁改）：全 2 参 ctor;断言仅状态（Failed/Completed/Cancelled/Downloading)+executions 计数。→新增可选第 4 参+catch 变量名调整零影响。
- 状态机/队列/限速/分段/磁盘/事件 84→114 增量测（DL-1):零 Message 断言涉及本作用域两文件。
→ 结论：**两处产品改动对既有 114 测试零断言冲击**，仅新增测做语义断言。

---

## 6. DL-8 文档腐 4 处（精确改前/改后）

### ① DownloadStateMachine.cs L6「七态」
- 改前：`下载任务状态机（D3.1，spec §3.4 七态）。`
- 改后：`下载任务状态机（D3.1，spec §3.4 八态）。`
- 依据：枚举实 8 态（L10-35;dl-kernel §3.1 交接偏差）。

### ② DownloadStateMachine.cs L30 Failed「终态」
- 改前：`失败（终态；可重试回 Queued——1.x 学费：失败任务不可原地直接重下）。`
- 改后：`失败（可重试回 Queued——1.x 学费：失败任务不可原地直接重下；终态仅 Completed/Cancelled，见 IsTerminal)。`
- 依据：转移表 L43 `Failed → Queued（重试）`;`IsTerminal`=Completed/Cancelled(L64-66);"终态"与可重试边自相矛盾。

### ③ TokenBucketSpeedLimiter.cs L9「1 秒」突发窗
- 改前：`- 突发容量=1 秒量（带宽复利快速起步，随后节流到配置；IDM 令牌桶同型）`
- 改后：`- 突发容量=0.1 秒量（BurstSeconds=0.1;带宽复利快速起步，随后节流到配置；IDM 令牌桶同型）`
- 依据：`BurstSeconds = 0.1`(L36-37);`CapacityFor=rate*BurstSeconds`(L105)。

### ④ SteamCmdProvider.cs L56「D4.4 才做…本阶段仅 SteamCmd」
- 改前：`// 0) 路由门（D4.4 才做多 provider 链回退；本阶段仅 SteamCmd)`
- 改后：`// 0) 路由门（D4.4 已落地 DownloadProviderRouter 主/回退链；非 SteamCmd 任务的直达门）`
- 依据：Router D4.4 已交付（L9-21 类注释+全链测试）。同文件 L60 运行时消息串「（多 provider 路由 D4.4）」**不改**（非注释，改=行为面变更出作用域）。

### 不做（腐 6 处中余 2 处）
- RouterTests L116 RateLimited「不路由类」过期注释=DL-9 地盘（禁碰，DL-9 处置）。
- overlap=32 注释=第 5 处，已由微修闭环（任务书声明）。

---

## 7. 新增测试设计（2 文件 6 测，预期 114→120)

### `tests/Swdm2.Downloads.Tests/Providers/RouterErrorSemanticsTests.cs`(3 测）
桩：真实 `HttpDirectProvider`+`HttpSegmentDownloader`(`InternalsVisibleTo` 生效）注入 `SendFunc`:首次调用=探针（返 206+ContentRange total=512+AcceptRanges bytes),后续=段请求抛目标异常；entry=WorkshopItem(PreviewUrl="http://localhost.test/dl7.bin",init-only)+DownloadTask(Provider=HttpDirect,DestinationDirectory=GetTempPath 可写）;`JsonResumeStore` 无参 ctor(DL-1 同款）；自建最小 `RecordingBus` 实现 `IDownloadEventBus`。
1. `Acl_Exception_Classified_As_Local_Not_Network`：SendFunc 抛 `UnauthorizedAccessException("模拟 ACL 拒绝")`→`ExecuteAsync` false;`LastError`=DownloadProviderException,Error==InvalidConfiguration(**≠ Network**);Message 含「UnauthorizedAccessException」+「模拟 ACL 拒绝」;InnerException=原异常。
2. `Non_Local_Exception_Remains_Network`：抛 `InvalidOperationException`→Error==Network（边界守卫：分类面不误扩）。
3. `Local_Classified_Error_Does_Not_Trigger_Fallback`:Router(primary=桩返 false+`LastError`=InvalidConfiguration 真实消息；fallback=计数桩）+NoRetry policy→false;fallback 调用 0 次；总线无「provider 已切换」消息。（=Router 侧 DL-7 语义断言扩充）

### `tests/Swdm2.Downloads.Tests/Queue/SchedulerErrorTextTests.cs`(3 测）
桩：2 参/4 参 ctor 混用；自建 RecordingBus;entry/轮询等待复刻 RetryTests 模式（WaitForStateAsync 8s 超时抛 TimeoutException)。
1. `Throwing_Executor_Preserves_Exception_Text_On_Bus`:4 参 ctor(注入 bus);executor 抛 `InvalidOperationException("模拟下载内核故障")`→Failed;`GetLatest(id).Message` 含类型+消息，State==Failed。
2. `Cancelled_Task_Emits_No_Failure_Message`:executor 抛 OCE→Cancelled;bus latest 为 null 或 Message 空（取消=用户意图不产诊断）。
3. `Without_Bus_Still_Transitions_To_Failed`:2/3 参 ctor(不注入 bus);executor 抛异常→Failed 无崩溃（构造兼容回归门）。

计数诚实：仅 Fact+Theory+InlineData;预期 **+6**,终门 `dlk_dl7_out.txt`=pass≈120 fail=0（若 DL-9 并行改测计数，以实测原文为准并在回执声明）。

---

## 8. 验收判据（逐条对 dl-kernel §8 DL-7 行）
1. 失败消息包含 ex 类型+message →L2 catch+§7 SchedulerErrorText 测 1;L4 message+§7 Router 测 1。
2. ACL 类错误不再误标 Network →L4 分类+§7 测 1(Error==InvalidConfiguration）。
3. RouterTests 语义断言扩充 →§7 `RouterErrorSemanticsTests` 3 测（作用域内新建文件承载，不改 DL-9 文件）。
4. 既有 114 测零回归 →§5 兼容性核查+终门 fail=0。
5. 树恒 0-0:每步编辑后 `dotnet build src\Swdm2.Downloads\Swdm2.Downloads.csproj -warnaserror` 0-0 落 `dlk_dl7_b<N>.txt`(串行锁：`swdm2\.buildtmp` 父级，先 `Get-Process dotnet` 确认无他域构建，try/finally 释放）。

---

## 9. 回滚方案
- 三产品改动各自独立、无交叉依赖，逐文件 git checkout 即回（DL-8 注释可任意序）。
- L2 回滚=去 bus 参数+catch 还原（无持久化/数据迁移）；L4 回滚=catch 还原（LastError 契约不变）；两新测试文件 rm 无依赖。
- 回滚后基线=dlk_dl7_base.txt(114/0）可复现验证。

## 10. 执行序列
1. 本文落盘 ✓
2. 基线门：TMP 化（.dtmp 先 mkdir) `dotnet run --project tests/DownloadsTestsDriver` → `dlk_dl7_base.txt`=114/0
3. 逐点改造+构建门：L2→b1;L4→b2;DL-8 注释（同批，3 文件）→b3
4. 新测试→b4（编译含测试作用域；测试运行见 5)
5. 终门：TMP 化驱动 → `dlk_dl7_out.txt`≈120/0
6. 交付回执→dl-kernel-lead
