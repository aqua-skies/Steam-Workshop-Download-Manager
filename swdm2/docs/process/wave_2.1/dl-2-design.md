# DL-2（P1）·下载重试层 ·四层重试轮廓接入·设计说明

> 2026-10-09 20:4x · dlk-dl2-retry-v2（直属 dl-kernel-lead）· DEV_PLAN_2.1 v1.1 波次 1 · 只写不 commit
> 范围：`src/Swdm2.Downloads/Providers/DownloadProviderRouter.cs`（自动重试）、`src/Swdm2.Downloads/Providers/DownloadRetryPolicy.cs`（新）、`src/Swdm2.Downloads/Queue/DownloadScheduler.cs`（重试相关：测试侧补零覆盖；产品代码判据落地论证见 §3.3）、`tests/Swdm2.Downloads.Tests/Providers/DownloadProviderRouterTests.cs`（追加重试区块+现有 6 行 Theory 注入 NoRetry 策略）、`tests/Swdm2.Downloads.Tests/Queue/DownloadSchedulerRetryTests.cs`（新）
> 锚点文件：接手报告 `takeover_2.1/dl-kernel.md`（DL-2 判据 §8 / 契约 §3.3 / 缺口 §5.4）；PCL2 范本 `takeover_2.1/dlk_pcl2_ref.md` §2.2（四层重试=①API 梯度重试→②源级熔断→③单退化→④任务级阈值，§6 不照抄 8 条）；DL-1 设计 `wave_2.1/dl-1-design.md`（flush 不变量+段级 3 次重试，本任务的第③层既有实现，只读引用）
> 验收判据（DEV_PLAN 定稿）：**Network 类错误自动重试（次数/退避可配置）+ 重试状态与剩余次数经事件总线可见 + 重试耗尽才置 Failed**

---

## 1. 现状（静态确证，file:line 实证）

### 1.1 Router 零重试零退避
`DownloadProviderRouter.ExecuteAsync`（DownloadProviderRouter.cs:67-118）单次执行链：
主 provider 一次 → false → 读 `IReportLastError.LastError` 的 SteamError → `RouteToFallback.Contains(e)`（L22-34，含 Network/Timeout/Blocked/AuthRequired/CircuitOpen/InvalidChecksum/CorruptAsset/RateLimited）则**立即**切 steamcmd fallback（一次性，L106-117）→ fallback false → return false → scheduler 置 Failed（DownloadScheduler.cs:120-123）。
- **零自动重试、零退避、零重试计数**（dl-kernel.md §7.3 差距 2/A9）。失败=用户手动 `DownloadScheduler.RetryAsync`（L60-66，Failed→Queued，**全域零测试**，dl-kernel.md §5.4）。
- 逃逸异常路径（t70 治理，L78-86/L110-117）= 显式 Failed 消息，本任务**不回退**该治理。

### 1.2 Core Backoff 原语=死配置（DL-2 依赖项确证）
grep 全 Core 域（`Exponential|Jitter|BackoffStrategy|ComputeBackoff|RetryDelay`）**零计算方法**；Backoff 原语=两个配置字段（Swdm2.Core/Options/SteamOptions.cs）：
- `int BackoffInitialMs { get; set; } = 5000`（L33-35，Range[100,60000]，注释「429 退避初始毫秒。B1 候选档下界 5000ms（1.x 经验值）」）
- `int BackoffMaxMs { get; set; } = 90000`（L37-39，Range[1000,600000]，注释「B1 候选档上界 90000ms」）
- 同族：`CircuitThreshold=5`（L41-43）、`CircuitCooldownMs=60000`（L45-47）。

消费现状（grep 全 src）：
| 域 | 消费点 | 状态 |
|---|---|---|
| Steam | `Resilience/Throttler.cs` 熔断器读 `CircuitThreshold` | 已消费 |
| App | `Boot/AppHost.cs:94` 装配 `SteamOptions`；`Configuration/SwdmConfiguration.cs:35` 绑定 | 已消费 |
| **Downloads** | **零引用** | **死配置**（本任务接通） |

`DownloadOptions`（Core/Options/DownloadOptions.cs）**无重试/退避字段**（MaxConcurrentDownloads/MaxChunkParallelism/ChunkTimeoutMs/OverlapBytes/…），且 Downloads 域零引用（dl-kernel.md §6 双真源风险=DL-3 范围，本任务不碰）。

**结论**：Core 无退避计算 API 可直接调用；DL-2 的"消费 Core 既有 Backoff API"= **BackoffInitialMs/BackoffMaxMs 作为退避初值/上限默认值的真源**，域内实现指数退避计算（不改 Core，遵守作用域）。消费通道=新增 `DownloadRetryPolicy.FromSteamOptions(SteamOptions)` 工厂（Downloads 域引用 Core Options 类型=依赖链合法方向 Core←Downloads）。

### 1.3 总线契约现状（Events 零改的依据）
`IDownloadEventBus.ReportProgressAsync(taskId, bytesReceived, totalBytes, state?, segments?, message?, ct)`（IDownloadEventBus.cs:16-18）——**message 通道已存在**，Router 既有"provider 已切换：…"（L99-102）与 t70 失败消息（L81-84/L112-115）均走该通道，`bytes=0/total=null/state=null`。`ProgressSnapshot`（ProgressSnapshot.cs:22-30）有 State/Message/Segments，**无重试计数字段**；加字段将迫使他域订阅方（sysfeat/gui）同步=超出"最小契约扩展"。Router 现有公开查询模式=`CurrentProviderFor(taskId)`（L42-43，ConcurrentDictionary）。

---

## 2. 选定设计：四层重试轮廓 → SWDM 落点

PCL2 §2.2 四层结构「轮廓整体移植、数值全实测、不照抄」（§4 映射表；§6 不照抄清单）。SWDM 的层级差异：PCL2=文件级线程池内重试；SWDM=任务级 provider 链（Router 一次 ExecuteAsync=一次完整下载尝试）。

| PCL2 层 | PCL2 值（**不照抄**） | SWDM 落点 | 本任务 |
|---|---|---|---|
| ① API 梯度重试（3 轮 10s/30s/4s+500ms 线性，403/404 不重试，429→10s） | ModNet.vb:44-88 | **`DownloadProviderRouter` 主 provider 自动重试**：Network 类错误（Network/Timeout/RateLimited）按指数退避重试 MaxAttempts 次 | ✅ 新增（§2.1） |
| ② 源级熔断（错误特征禁源，FailCount≥阈值且零进度） | ModNet.vb:1079-1084 | 既有：Router `RouteToFallback` 一次性切源 steamcmd + Steam 域熔断器（CircuitOpen 独立码，消费 SteamOptions.CircuitThreshold/CircuitCooldownMs） | 既有，**只读引用**（禁源注册表=遗留上升项 §5） |
| ③ 单退化重试（Retried 仅一次全源单线程） | ModNet.vb:1105-1120 | 既有：steamcmd fallback（单次回退）+ DL-1 段级 InvalidChecksum attempt≤3 整段重试（dl-1-design.md §2.2，**禁碰**） | 既有，**只读引用** |
| ④ 任务级阈值 `min(10000,max(剩余×8,线程×8+3))` | ModNet.vb:1350 | **Router 自动重试耗尽→return false→scheduler 置 Failed**（Failed=仅自动重试+回退链双耗尽后）；手动 `RetryAsync`（Failed→Queued）补零测试 | ✅ 判据落地（§3.3）+测试 |

### 2.1 Router 层自动重试（第①层，判据核心）
**重试集合** = `{ SteamError.Network, SteamError.Timeout, SteamError.RateLimited }`（"Network 类错误"判据口径）。
- **不重试类**（判定依据=重试是否可能改变结果，PCL2「403/404 不重试」同构）：
  - `Blocked/AuthRequired`：区域/账号问题，重试必然同结果（蒸汽原则=不把已知会失败的事再试一遍，Router 既有注释 L15）→ 直接回退（②层）。
  - `CircuitOpen`：熔断冷却 60s（SteamOptions.CircuitCooldownMs），指数退避窗内不会恢复→直接回退。
  - `InvalidChecksum/CorruptAsset`：DL-1 段层已重试 3 次（③层），Router 层不重复→直接回退。
  - `Cancelled/NotFound/InvalidConfiguration/Deserialization`：非 RouteToFallback，快速 false（既有语义不变）。
- **退避公式**（指数，PCL2 线性 500ms 的 SWDM 化）：`delay = min(BackoffInitialMs * 2^(attempt-2), BackoffMaxMs)`（attempt≥2；attempt 2 等初值，3 等初值×2…封顶 BackoffMaxMs）。
- **流程**（ExecuteAsync 主 provider 首次失败后，若 ∈ 重试集合）：
  ```
  for attempt = 2..MaxAttempts:
      delay = policy.GetBackoff(attempt)
      bus.ReportProgressAsync(taskId, 0, null, state: null,
          message: $"自动重试 {attempt-1}/{MaxAttempts-1}（剩余 {MaxAttempts-attempt+1} 次），{delay.TotalMilliseconds}ms 后重试：{providerError}")
      await Task.Delay(delay, ct)   // ct 取消 → OCE 传播（取消优先于重试）
      ok = await _primary.ExecuteAsync(entry, ct)
      if ok → return true（不回退）
  // 耗尽 → 走既有 RouteToFallback 回退链（②层，代码路径不变）
  ```
- **剩余次数定义**：`remaining = MaxAttempts - attempt`（attempt=当前尝试序号，含首次；MaxAttempts=**总尝试次数上限**）。消息文本含剩余次数→判据「重试状态与剩余次数经事件总线可见」。message 与既有切换/失败消息同通道同款（bytes=0/total=null/state=null，不污染下载中状态；EMA 影响同既有失败消息路径，一致）。
- **结构化查询补充**：Router 公开 `RetryStatusFor(taskId)`（record `(int Attempt, int Remaining)`，ConcurrentDictionary，`CurrentProviderFor` 同模式）——零总线契约改动下给消费方（sysfeat/gui 后续接线）机器可读通道。**本任务不接线 UI**（跨域）。
- **构造可配置**（判据「次数/退避可配置」）：Router ctor 加可选参数 `DownloadRetryPolicy? retryPolicy = null`（默认 `DownloadRetryPolicy.Default`→生产默认启用自动重试；测试注入零退避策略加速）。装配接线=App 域 `AppHost.cs:94-95` 已 new SteamOptions/DownloadOptions，一行 `DownloadRetryPolicy.FromSteamOptions(steam)` 即接通死配置（**跨域对齐请求 §6**，App 域不在我作用域）。

### 2.2 DownloadRetryPolicy（新，Providers/）
```csharp
public sealed record DownloadRetryPolicy(int MaxAttempts = 3, int BackoffInitialMs = 5000, int BackoffMaxMs = 90000)
{
    public static readonly DownloadRetryPolicy Default = new();        // 对齐 SteamOptions 默认值（5000/90000）
    public static readonly DownloadRetryPolicy NoRetry = new(MaxAttempts: 1); // MaxAttempts=1=只试一次=兼容既有行为（现有 13 例测试注入）
    public static DownloadRetryPolicy FromSteamOptions(SteamOptions o) => new(3, o.BackoffInitialMs, o.BackoffMaxMs);  // ← 消费 Core Backoff API
    public TimeSpan GetBackoff(int attempt);   // attempt<2 → Zero；min(initial*2^(attempt-2), max)（int 溢防御：用 long 中转+Math.Min）
    public bool IsRetryable(SteamError e);
    public void Validate();  // MaxAttempts∈[1,10]、BackoffInitialMs∈[100,60000]、BackoffMaxMs∈[1000,600000]、initial<=max（违例 ArgumentOutOfRangeException）
}
```
- MaxAttempts=3 默认=对齐 PCL2「3 轮」+ DL-1 段级 3 次（域内一致性）。
- **全部默认值标「待实测重标定」**（§4 默认值清单：先问"能否更短/能否更小"，不照抄 PCL2 500ms/10s）。

### 2.3 Scheduler 层（判据「重试耗尽才置 Failed」+零覆盖清零）
- **产品代码不改**：`RunEntryAsync`（DownloadScheduler.cs:118-124）既有 `success→Completed / false或异常→Failed` 转移已满足判据——Router 自动重试耗尽才 return false。`RetryAsync`（L60-66）= 手动重试入口，**保持即时重排队**（Failed→Queued 经 RequeueAsync）。
- **手动重试不接退避的决策理由**：①自动重试是"机器对瞬时故障的宽容"，退避避免雪崩；手动重试是"用户显式意图"，立即响应=用户体感优先（PCL2 无手动重试无参照；SWDM 独有的 DL-6 接线入口）。②若 RateLimited 下手动重试立即再失败，用户可见失败消息+可再次手动重试，语义清晰不混淆。③退避在 Router 自动层已闭环。
- **补零覆盖**（dl-kernel.md §5.4：RetryAsync/RequeueAsync 双零）：新建 `Queue/DownloadSchedulerRetryTests.cs` 5 例（§6）。

### 2.4 Events 层：最小契约扩展=零改动
- 重试状态+剩余次数→**既有 message 通道**（Router 既有消息同款，判据"经事件总线可见"✅，行级文本立即可见，与 t70「显式失败不静默」一脉相承）+ `RetryStatusFor` 结构化查询。
- **不加 ProgressSnapshot 字段的理由**：加字段=迫使他域订阅方同步（sysfeat/gui），超出"最小契约"；状态机事件层（调度器转移点补发状态事件）=**DL-6 范围**（dl-kernel.md §3.4 关键域内缺口），本任务不越界。设计边界明确写入，避免与 DL-6 冲突。

---

## 3. 备选方案评述（为何没选）

| 备选 | 评述 |
|---|---|
| **Scheduler 层做自动重试**（Failed 后调度器自动重排队+退避） | 失败后任务离开执行槽，状态机 Failed→Queued 重走全链（Preparing→Downloading），provider 需重头初始化（SteamKit 会话重连）=重试成本高且状态机语义混淆（Failed 语义=需要用户关注）；Router 层重试=同一次执行内重试，零状态机改动、零槽释放。**否** |
| **手动 RetryAsync 也加退避** | 用户显式意图被退避延迟=体感差（见 §2.3 理由）。**否**（设计决策已论证） |
| **ProgressSnapshot 加 RetryCount/RetryRemaining 字段** | 契约变更迫使他域同步（sysfeat/gui 订阅方），非"最小"；message+查询双通道已满足判据。**否**（DL-6 统一处理状态事件层时再评估） |
| **退避照抄 PCL2 500ms 线性 / 429→10s 固定** | 经验复验纪律：PCL2 面向 BMCLAPI/MC 生态（dlk_pcl2_ref.md §3 全标注"先问能否更短"）；本任务取指数退避+Core 真源（SteamOptions）+默认值回执请求重标定。**否** |
| **RateLimited 特例更长退避（PCL2 429→10s）** | 语义合理（节流窗恢复慢）但策略复杂度+1（双曲线）；RateLimited 已 ∈ 重试集合享同一指数曲线（默认 5s/10s/20s 已足够保守）。**否**（重标定时若观测到 429 重试有效率问题再加分层） |
| **源级熔断新建禁源注册表**（PCL2 第②层完整移植） | 跨任务共享状态，dl-kernel.md §3.3/§5 已标**遗留上升项**（DL-2/G5 调度器域）；既有 CircuitOpen+RouteToFallback 已覆盖单次会话语义。**否**（上升 §5） |
| **在 HttpSegmentDownloader 段层做 Network 重试** | DL-1 已交付的禁碰地盘（Segments/**）；段级 HTTP 错误重试=DL-3/DL-7 参数外部化后的单点增强，超出 DL-2 判据（判据=任务级 provider 链）。**否**（边界遵守） |

---

## 4. 改动清单（file:line 前后）

| 文件 | 改动 |
|---|---|
| `Providers/DownloadRetryPolicy.cs`（新） | 重试策略 record：默认值（对齐 SteamOptions 5000/90000/3）、`NoRetry`、`FromSteamOptions`（消费 Core Backoff API）、`GetBackoff(attempt)` 指数退避、`IsRetryable`、`Validate` |
| `Providers/DownloadProviderRouter.cs` | ctor 加可选 `DownloadRetryPolicy? retryPolicy = null`（默认 Default）；新增自动重试循环（§2.1 流程，主 provider Network 类失败后，退避+消息+重试，耗尽走既有回退链）；新增 `RetryStatusFor(taskId)` 公开查询；`AutoRetryable` 集合（Network/Timeout/RateLimited）；类注释更新（重试轮廓+四层映射） |
| `Queue/DownloadScheduler.cs` | **产品代码零改**（判据由 Router+既有转移满足，§2.3 论证）；如必要仅注释更新（标注 RetryAsync 手动语义=即时、自动重试在 Router 层） |
| `Events/**` | **零改**（最小契约=既有 message 通道，§2.4） |
| `tests/Swdm2.Downloads.Tests/Providers/DownloadProviderRouterTests.cs` | 现有 13 例：6 行 Theory `Failing_Primary_Routes_To_SteamCmd_Fallback` 等 Router 构造全部注入 `DownloadRetryPolicy.NoRetry`（MaxAttempts=1 → 零行为变化，断言不动=零回归证据）；追加重试区块 9 方法（§6） |
| `tests/Swdm2.Downloads.Tests/Queue/DownloadSchedulerRetryTests.cs`（新） | RetryAsync/RequeueAsync 零覆盖清零 5 例（§6） |

**Driver 计数预期**：94（DL-1 基线）+ Router 重试区块 15（4 Fact + Theory 3 行 + Theory 5 行 + 3 Fact）+ Scheduler 5 Fact = **114**。驱动计数=反射展开（Fact 数+Theory 行数，SP-3 纪律）。

---

## 5. 遗留/上升 captain 项

1. **App 装配接通死配置**（跨域，App 域不在我作用域）：`AppHost.cs:94-95` 已 new SteamOptions；建议装配 `new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.FromSteamOptions(steam))`——一行接通 Core Backoff 死配置。本任务产品默认值=Default（与 SteamOptions 默认一致），装配前 Router 自动重试已默认启用（判据成立不依赖装配）。
2. **默认值重标定**（§7 清单全部标「待实测」）：core-lead 对齐 SteamOptions.BackoffInitialMs/BackoffMaxMs 在**下载任务级重试**场景的取值（B1 标定任务原本针对 429 元数据退避，语义有重叠但场景不同）。
3. **禁源注册表**（PCL2 第②层完整移植）=跨任务共享状态，属调度器域（dl-kernel.md §3.3 已标；本任务②层=RouteToFallback 一次性切源+CircuitOpen，覆盖单会话语义）。
4. **UI 接线 `RetryStatusFor`/消息文本**=sysfeat/gui 域（本任务只提供通道）。
5. **段级 HTTP 错误重试**（HttpSegmentDownloader 段层 Network 重试）=DL-1 禁碰地盘，留 DL-3/DL-7 后续。
6. **scheduler 异常丢文本**（catch L130-134）=DL-7 范围（L2 遗留），本任务不碰。

---

## 6. 新增测试（验收判据映射）

### 6.1 DownloadProviderRouterTests.cs 追加（重试区块）
1. `Network_Error_Auto_Retried_To_Success`（Fact）— stub 主 provider 前 2 次 Network/第 3 次 true；`new DownloadRetryPolicy(3, 0, 0)`（零退避）→ ok=true、primary.Invocations==3、fallback.Invocations==0、消息含「自动重试」「剩余」。**判据：自动重试**
2. `Retry_Exhausted_Then_Fallback_Succeeds`（Fact）— 主恒 Network + fallback 恒 true → ok=true、primary==3、fallback==1、消息序列含「剩余 0 次」后接「provider 已切换」。**判据：重试耗尽才回退**
3. `Retry_Exhausted_Then_Fallback_Fails_Returns_False`（Fact）— 主恒 Network + fallback 恒 false → ok=false（scheduler 侧将置 Failed=判据「耗尽才 Failed」的 Router 侧前提）。**判据：耗尽才 Failed**
4. `Non_Retryable_Error_Skips_Auto_Retry`（Fact）— Blocked → primary.Invocations==1（零重试）直接回退。
5. `Policy_IsRetryable_Classifies_Network_Errors`（Theory×3：Network/Timeout/RateLimited）— `DownloadRetryPolicy.Default.IsRetryable(e)`=true（重试集合口径）。
6. `Policy_GetBackoff_Is_Exponential_And_Capped`（Theory×5：(2,1000)(3,2000)(4,4000)(5,8000)(6,8000)，initial=1000/max=8000）— 指数+封顶纯单元。**判据：退避可配置**
7. `Retry_Status_And_Remaining_Visible_Via_Bus`（Fact）— 消息含「剩余 2 次」「剩余 1 次」+ `RetryStatusFor(id)` 返回 (Attempt, Remaining) 与消息一致。**判据：状态+剩余次数经总线可见**
8. `Retry_Backoff_Await_Respects_Cancellation`（Fact）— initial=20000；启动 ExecuteAsync 后 50ms `cts.Cancel()` → `await Assert.ThrowsAnyAsync<OperationCanceledException>`（取消优先于重试，不吞 OCE 铁律）。
9. `Default_Policy_Matches_SteamOptions_Backoff`（Fact）— `DownloadRetryPolicy.Default == DownloadRetryPolicy.FromSteamOptions(new SteamOptions())`（5000/90000/3）+ `Validate()` 通过。**消费 Core API 的测试证据**

### 6.2 DownloadSchedulerRetryTests.cs（新，零覆盖清零）
10. `Retry_Unknown_Task_Id_Returns_False`（Fact）
11. `Retry_Failed_Task_Requeues_And_Reruns_To_Completion`（Fact）— TCS 控制的 stub executor：第 1 次执行 false→Failed→RetryAsync(id)→true（重排队）→第 2 次执行 true→最终 Completed。**顺带覆盖 RequeueAsync 零缺口**
12. `Retry_Ineligible_Terminal_State_Returns_False`（Fact）— entry→Cancelled 终态 → false。
13. `Retry_Downloading_State_Returns_False`（Fact）— TCS 卡住执行中（Downloading）→ RetryAsync 返回 false → 释放完成（防覆盖执行中态非法重排队）。
14. `Retry_Does_Not_Requeue_Completed_Task`（Fact）— 完成后 RetryAsync→false（终态保护=Failed→Queued 是唯一合法重试边）。

### 6.3 现有 13 例回归保护
`Failing_Primary_Routes_To_SteamCmd_Fallback`（6 行）、`NonRouteable_Errors_Fail_Fast_Without_Fallback`（3 行）、2 个逃逸异常 Fact、`Successful_Primary_Does_Not_Fall_Back`、Integration 1 例——全部注入 `NoRetry` 策略（MaxAttempts=1），**断言零改动**：注入后 Router 行为与 DL-1 基线逐字节一致（NoRetry=首次失败即走既有路由），是"新增重试不破坏既有行为"的回归证据。

**证据基线**：改前 `dotnet run --project tests/DownloadsTestsDriver` = `pass=94 fail=0`（dlk_dl2_base2.txt，20:2x，30692ms；前任 dlk_dl2_base.txt 13:42:24 同口径 94/0，双证一致）。目标 pass=114 fail=0。

---

## 7. 消费面+默认值清单（回执核心，全部标「待实测重标定」）

### 7.1 Core Backoff 消费面（本次接通）
| API | 签名 | Core 默认 | DL-2 消费点 | 重标定建议（先问"能否更短/更小"） |
|---|---|---|---|---|
| `SteamOptions.BackoffInitialMs` | `int {get;set;} = 5000`，Range[100,60000] | 5000 | `DownloadRetryPolicy.FromSteamOptions` → Router 退避初值 | 下载任务级重试对 Steam CDN 抖动：**1000-2000ms 待扫描**（5000 为 429 元数据场景经验值，下载链故障恢复常亚秒级；过长=用户看到"失败中"空窗） |
| `SteamOptions.BackoffMaxMs` | `int {get;set;} = 90000`，Range[1000,600000] | 90000 | Router 退避上限 | **30000ms 待扫描**（90s 封顶后单任务最坏等待 3×90s 级，UI 体感差） |
| `SteamOptions.CircuitThreshold` | `=5` | 5 | Steam 域熔断器（既有，本任务只读引用） | 不在本次范围 |
| `SteamOptions.CircuitCooldownMs` | `=60000` | 60000 | 同上 | 同上 |

### 7.2 域内新增默认值（DL-2 自己的参数）
| 参数 | 默认 | 依据 | 重标定 |
|---|---|---|---|
| `DownloadRetryPolicy.MaxAttempts` | 3 | PCL2 3 轮（dlk_pcl2_ref.md §3）+ DL-1 段级 3（域内一致）；**不照抄**数值，仅结构对齐 | 扫描 {2,3,4}：重试有效率/失败率 |
| 退避曲线 | 指数 `min(initial·2^(attempt-2), max)` | PCL2 线性 500ms 的 SWDM 化；指数=对持续故障更快收敛到回退 | 真链观测 attempt 分布 |
| Router 默认策略 | `Default`（3/5000/90000） | 生产默认启用判据；与 SteamOptions 默认一致便于装配对齐 | 随 §7.1 联动 |
| `NoRetry`（MaxAttempts=1） | — | 测试兼容既有行为（现有 13 例注入）+ 未来"禁用自动重试"配置位 | — |

**诚实标注**：以上默认值**均未经真网络重标定**（本机 Kestrel 无判别力=calibration_2 已述）；DL-2 交付=可配置机制+回执请求，**不是**数值结论。

---

## 8. 环境与执行纪律（对齐任务书）
- 基线复跑先行门已过（dlk_dl2_base2.txt，94/0，30692ms）；驱动不带 `--no-build`（DL-1 陷阱 #2 同款）；TMP/TEMP 工作区化（`.dtmp`）。
- 构建串行化：父目录 `.buildtmp` 为陈旧残留（11:21-11:39 创建，9h 前）判为无在跑构建后开跑。
- 只写不 commit；不越 Segments/Disk（DL-1 地盘）；不改 Core/Steam/App/UiTests/docs(research2|design)。
- 工具报错当轮追因；pwsh 语法（bash 路由 PS 5.1，`&&` 非法）。
