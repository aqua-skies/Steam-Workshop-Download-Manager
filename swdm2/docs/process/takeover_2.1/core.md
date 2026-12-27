# 核心基础域（Swdm2.Core）接手报告 + 2.1 开发计划草案

**负责人**：core-lead（次级 leader）
**日期**：2026-10-08
**执行方式**：core-lead 只协调，盘点由 2 名 subagent 只读执行（零修改、零构建、零测试执行）
- 子域 A（core-domain-a）：Domain + Results
- 子域 B（core-infra-b）：Paths + Options + Caching + Credentials + Logging + CoreTestsDriver
**状态**：本轮为接手 + 规划轮，未写任何产品代码、未改任何 bug、未新增测试、未 commit。本文件是唯一产出物。

---

## 第一部分：领域接手报告

### 1. 现状（类型清单与契约）

**Domain/（9 类型 + 1 枚举）**
- 4 个强类型 ID，均为 `sealed record` + `private readonly` 字段 + 校验 init-only `Value`：
  - `AppId`（int，`AppId.cs:5`，ctor :18，TryParse :21，`explicit operator int` :32；守卫仅 `value != 0`）
  - `PublishedFileId`（ulong，:8，ctor :21，TryParse :24，`explicit operator ulong` :35，拒 0）
  - `UgcId`（ulong，:9，ctor :22，TryParse :25，`explicit operator ulong` :36，拒 0）
  - `DownloadTaskId`（Guid，:4，ctor :17，TryParse("D") :20，静态工厂 `New()` :30，拒 `Guid.Empty`；**无显式转换运算符，与其余三 ID 风格不一致**）
- 5 个实体，均 `sealed record` + init-only 属性：
  - `DownloadTask`（:20，内含枚举 `DownloadProvider` :4-14；ctor :43-49；**无任何字段校验**）
  - `GameInfo`（:7，`Aliases` 为 `IReadOnlyList<string>`，ctor 内 `.ToArray()` :26；手写 Equals :31-36 + GetHashCode :39-48）
  - `WorkshopItem`（:7，`Dependencies` 为 `IReadOnlyList<PublishedFileId>`，ctor 拷贝 :43；手写 Equals/GetHashCode :50-79）
  - `CollectionDetails`（:6，`ChildIds`，ctor 拷贝 :21；**零测试覆盖**）
  - `ModLibraryEntry`（:4，纯标量，record 默认相等）

**Results/**
- **关键修正**：核心结果类型是 `Result<T, TErr>`（双参数，`TErr : struct, Enum`，`Result.cs:9`），**不是交接声明中的 `Result<T>`**。它是 `readonly struct`（值类型），成员：`IsOk` :12、`Value` :15、`Error` :18、私有 ctor :20-25、`Ok(T)` :28、`Fail(TErr)` :31、`Deconstruct` :34-39、`Map<TNext>` :42（`where TNext:notnull`）、`MapError<TErrNext>` :46、`Bind<TNext>` :50（`where TNext:class`）、`Match` :54-62、`GetValueOrThrow(string?)` :65-66、相等性 :69-75。无隐式转换运算符。
- `DownloadError`（:7，纯枚举 10 成员）、`SteamError`（:7，纯枚举 14 成员）：**无错误码、无严重度/类别、无消息载荷**；消息组装唯一点在 `Result.cs:66`（`"操作失败：{Error}"`），UI 文案在消费者侧。`Cancelled`/`InvalidChecksum` 在两枚举重复定义（DownloadError.cs:16,26 vs SteamError.cs:48,34），无跨域翻译桥接。

**Paths/**
- `AppFolderName = "SWDM"`（`PathService.cs:16`，private const；盘点范围内唯一目录名常量，"全库唯一"未核实——grep 超时）。`PortableMarkerFileName = "swdm2.portable"`（:15）。
- `IPathService` 9 成员（`IPathService.cs:9-36`）：Root、Mode、SteamCmdDirectory、WorkshopContent(AppId)、DownloadStaging(DownloadTaskId)、LogDirectory、ConfigFile、CredentialsFile、EnsureDirectories()。
- 数据根：Installed = `%APPDATA%\SWDM`（:69-70）；**Portable = `AppContext.BaseDirectory`**（:44,68）。
- 派生路径全部基于 Root：steamcmd `<Root>/steamcmd`（:23）、workshop content `<Root>/steamcmd/steamapps/workshop/content/<appid>`（:49-51）、config `<Root>/config.json`（:27）、logs `<Root>/logs`（:25）、credentials `<Root>/credentials.bin`（:30）、staging `<Root>/downloads/staging/<taskId>`（:53-55）。`EnsureDirectories` 幂等（:58-64）。
- `PathMode = { Portable, Installed }`（`PathMode.cs:6-13`），构造锁定不可变；切换 = 新建实例、Root 隔离（PathServiceTests.cs:90-110）。测试注入：`PathService(mode, rootOverride)`；`Detect()` 静态工厂按 exe 同级 `swdm2.portable` 标记判定（:39-47）。

**Options/**
- `DownloadOptions` 8 字段：MaxConcurrentDownloads=1[1,8]、MaxChunkParallelism=8[1,32]、MaxSpeedBytesPerSecond=0、ChunkTimeoutMs=5000[500,120000]、OverlapBytes=32[0,4096]、UseSparsePlaceholder=true、MaxConnectionsPerServer=8[1,32]、ProgressThrottleMs=100[16,1000]（后 4 项已 D4.8 锁定，前 4 项待重标定）。
- `SteamOptions` 8 字段：Proxy=SystemProxy、CustomProxyUrl、ThrottleMs（类默认 `Array.Empty<double>()`，appsettings.json 起点 [1000,1000]）、MaxConcurrentMetadataQueries=2、BackoffInitialMs=5000、BackoffMaxMs=90000、CircuitThreshold=5、CircuitCooldownMs=60000、MaxConnectionsPerServer=2（全部待重标定）。
- `PathOptions` 2 字段：ForceMode（PathMode?，null=自动检测）、CustomRoot（string?）。
- `ProxyMode = { Direct, SystemProxy, Custom }`（三态）。

**Caching/**
- `IAsyncCache<TKey, TValue>`（TValue:class, TKey:notnull）唯一方法 `GetOrAddAsync(key, factory, ttl, ct) → Task<TValue?>`。
- **TTL 是逐调用参数**（`AsyncCache.cs:25,48`），**不是硬编码**；AsyncCache 及其测试中不存在 300。
- 逐出：无后台逐出、无容量上限，惰性失效（`TryGetFreshEntry` :59-68），过期条目残留内存直到同键再访问或 `Clear()`（:82）。
- 并发：`ConcurrentDictionary`（:14）+ 每键 `SemaphoreSlim(1,1)` single-flight（:16,34-35）；**信号量常驻不回收**（:53 注释自认内存增长与不同键数成正比）。
- 值工厂语义：快路径克隆 → 锁内二次查 → 工厂 → 存克隆（生产侧隔离）→ 返回调用方原对象（:48-49）；null 也缓存（负缓存）。**工厂异常传播不吞**（IAsyncCache.cs:20-21；AsyncCacheTests.cs:126-147）。克隆器为构造参数，默认 JSON 往返（:75-76）。

**Credentials/**
- `ICredentialStore`：GetPasswordAsync（不存在返回 null 不抛）、SetPasswordAsync（空密码抛 ArgumentException）、DeleteAsync（幂等）。
- `DpapiCredentialStore`：**DPAPI 范围 = CurrentUser**（:44,68，无 LocalMachine），**entropy = null**；存储 `<Root>/credentials.bin` = JSON 字典 账号→Base64(DPAPI 密文)（:108）；原子写 .tmp + File.Move（:116-130）；单写者 SemaphoreSlim（:21）。
- 失败路径：CryptographicException→CredentialStoreException"凭据解密失败（文件损坏或由其他用户/机器生成）"（:47-51）；FormatException→"凭据文件格式损坏"（:52-56）。`[SupportedOSPlatform("windows")]`（:17）；明文 ZeroMemory（:83）；OrdinalIgnoreCase 字典（:104,112）。

**Logging/**
- `IRedactionPolicy`：`string Redact(string? text)`。
- `RegexRedactionPolicy` 三正则（Compiled+IgnoreCase+CultureInvariant）：① 键值标记型（password|passwd|pwd|secret|token|api_key|otp|验证码等 + `[:=：]` 值→***，:16-18）；② 授权头 Bearer|Basic|Steam 令牌（:21-23）；③ 邮箱（:26-28）。Placeholder="***"（:31）。**cookie 不在显式正则中**；裸串无标记不可识别（诚实边界）。

**工程基线**
- csproj：net8.0，唯一包引用 `System.Security.Cryptography.ProtectedData 8.0.0`，**无 UseWPF/PresentationFramework**——Core 无 WPF 依赖 ✓（DpapiCredentialStore 的 Windows 平台限定 ≠ WPF 依赖）。
- 测试 25 个 [Fact]（StrongIds 7 / Immutability 7 / Result 11），**0 个 [WpfFact]**。
- `CoreTestsDriver/Program.cs`：反射执行 [Fact]/[Theory]+InlineData；**MemberData/ClassData 静默 skip（假绿风险）**；不支持 Dispose；字典序无并行（不得有顺序依赖）。

### 2. 健康度

**健康**：
- 强 ID 不可变最强档成立；`Result<T,TErr>` 显式错误传播成立（`GetValueOrThrow` 明确禁吞错，`Error_Enums_Have_Contract_Members` 测试全量遍历两错误枚举——Enum.IsDefined 契约守护）。
- 异常传播纪律在 Caching（工厂异常不吞）与 Credentials（净化异常）均成立。
- PathService 双目录设计（Installed %APPDATA%\SWDM / Portable AppContext.BaseDirectory）清晰，构造锁定不可常，测试可注入。
- AsyncCache 并发设计（single-flight + 双向隔离）扎实，10 个测试覆盖并发/过期/失败传播。

**亚健康**：
- `Result` 的真实形态（双参数泛型）与所有交接文档/口头表述（"Result<T>"）不符——**命名级 misinformation 风险**，跨域协作者可能按错误契约使用。
- ImmutabilityTests 是**纯手写 per-type**（无反射扫描、无特性标记、无 Frozen 断言）——新类型不自动获得覆盖，依赖开发者自觉补测试。
- Options 大量默认值代码自标"待重标定"（DownloadOptions 4 项 + SteamOptions 7 项）。

### 3. 遗留问题（交接核对红旗）

| # | 遗留问题 | 证据 |
|---|---|---|
| L1 | **交接声明③不成立**：%LOCALAPPDATA%\Swdm2\current（Velopack exe 目录）在 Core 中**不存在任何引用**；Core 唯一 exe 语义是 Portable Root=AppContext.BaseDirectory（PathService.cs:44,68）。该路径属 App/Velopack 层 | 子域 B 全量通读 |
| L2 | **交接声明④前提不成立**："AsyncCache 联想缓存 300s"——TTL 是逐调用参数，非硬编码；300s 消费方在 Core 外（疑为 Steam 域游戏搜索，未核实） | AsyncCache.cs:25,48 |
| L3 | **AppId 负数漏洞**：ctor 守卫仅 `value != 0`（:13），放行负数；与文档"正数"（:9）及 TryParse `v<=0`（:24）口径不一致 | AppId.cs:9,13,24 |
| L4 | **CollectionDetails 零测试覆盖** | ImmutabilityTests 无对应 [Fact] |
| L5 | **实体防御拷贝可被 init setter 绕过**：ctor 内 .ToArray() 防御拷贝只守 ctor 路径；`new T{...}` 或 `with{...}` 经 init setter 注入的集合不拷贝，外部突变可污染领域实例 | GameInfo.cs:16+26、WorkshopItem.cs:31+43、CollectionDetails.cs:15+21 |
| L6 | **命名误导**：`Result<T,TErr>` 双参数在交接中记为 `Result<T>` | Result.cs:9 |

### 4. 技术债（按优先级，含 file:line）

**P0（潜在行为 bug）**
1. AppId 负数漏洞（L3）：`AppId.cs:13-15/24/9` 三方口径不一致
2. DpapiCredentialStore `ReadEntriesAsync` 的 `JsonException` **未包装**（:108 裸抛）：只包装了 CryptographicException/FormatException，坏 JSON 顶层数组/纯文本会突破"只抛 CredentialStoreException"边界
3. Driver 假绿风险：MemberData/ClassData 静默 skip（Program.cs:23-28），新测试若误用将不执行

**P1（不变量/契约弱点）**
4. 实体 init setter 绕过防御拷贝（L5）
5. CollectionDetails 零测试（L4）
6. `Result.Ok(null)` 无守卫（Result.cs:28），:43/47/51/55/60 全靠 `Value!` 硬过
7. `Map:notnull` vs `Bind:class` 约束不齐（Result.cs:42 vs :50）：struct 值无法走 Bind
8. AsyncCache 无逐出 + 信号量常驻 = 无界内存增长面（:16,:53；Clear() 无自动调用点）
9. DPAPI 可移植性：CurrentUser + entropy=null → 密文绑定本机本用户，换机/重装/换账户不可解；无熵值 = 同机同用户进程读文件即可解密，安全性隐性依赖 %APPDATA% 默认 ACL

**P2（一致性/卫生）**
10. DownloadTaskId 缺显式转换运算符（与其余三 ID 不一致）
11. DownloadTask 无字段校验（DestinationDirectory :32,48、Title/Name 等）
12. DownloadTask.CreatedAtUtc 默认 `DateTime.UtcNow` 非确定（:38），Kind==Utc 未校验
13. Cancelled/InvalidChecksum 双枚举重复定义，无跨域翻译桥接
14. 数组字段类默认必须 `Array.Empty<T>()`（ConfigurationBinder 追加坑，SteamOptions.cs:19-27）
15. 明文返回值无生命周期契约：GetPasswordAsync 返回 ReadOnlyMemory<char> 明文句柄，消费侧清零无契约
16. JSON 默认克隆器隐含约束未在接口层声明（私有状态/委托的 TValue 会静默丢字段）
17. 魔法字符串重复："downloads/staging" 在 PathService.cs:53 与 :62 两处硬编码；4096 bufferSize 两处（DpapiCredentialStore.cs:107,124）
18. IAsyncCache.cs:8 XML 注释转义损坏
19. 标点笔误：SteamError.cs:45,48 全/半角括号混用
20. 无 XML doc 的公共 ctor 多处

---

## 第二部分：核心基础域 2.1 开发计划草案

**大方向背景**（2026-10-08 用户追加， captain 广播，草案吸收）：
- A. 信息架构重构：以"游戏"为核心（启动=选一款游戏；mod 工坊/新闻/价格=该游戏下级分区；下载/库/设置=全局）
- B. 价格模块：ITAD 公用 API / 本地大模型两渠道；现价/史低/价格变化；字段来源诚实标注（ITAD/LLM+时效+置信），LLM 幻觉不得呈现为确定事实
- 原始 2.1 议题：新闻模块

**本域设计原则**（captain 指定）：只定义不可变值对象 + 明确契约，**行为放上层**；ImmutabilityTests 模式套用到新类型。

### 任务拆分

#### C1 新闻领域模型原语（Domain/）
**交付物**：`NewsId`、`NewsItem`、`NewsSource`（枚举）、`NewsError`（枚举）
**设计要点**：
- **主键策略（与 research.md 议题②/D4/D6 对齐后的纠正）**：新闻两通道主键形态不同——ISteamNews 条目 gid（数值字符串）vs store RSS 条目 guid（URL 字符串）。`NewsId` **以 string 承载**（强类型包装 readonly 字段，非裸 string、非 int）比照抄 AppId 更稳妥；守卫=非空非空白；TryParse 拒空。AppId.cs 数值模板不直接适用，须新建 string 承载的 ID 模板；gid 亦可作为 NewsItem 的稳定主键字段（D4 收藏/已读的基础）
- `NewsItem` 照抄 `WorkshopItem.cs`（init-only 标量 + 可空字段 + 集合只读 + ctor 拷贝 + 手写 Equals/GetHashCode）；**集合必须 ctor 拷贝 + init setter 二次拷贝**（修 L5 模式，新类型不带旧债）；按 D6 补 `feedlabel`/来源字段（来源徽章承载）；新闻两通道零账号零 key（research 实测：ISteamNews 匿名 200 + store RSS 匿名 200）→ **不消费 ICredentialStore，C1 无凭据依赖**
- `NewsSource` 照抄 `DownloadProvider`（DownloadTask.cs:4-14）形态；`NewsError` 仿 `SteamError.cs` 新建，**不复用 SteamError**（避免跨域语义耦合）；错误传播一律走 `Result<T, NewsError>`
**验收判据**：
1. 4 个类型全部 `sealed record`，无 public setter，无 mutable 静态字段
2. NewsId: ctor 拒空/空白；TryParse 拒空；equality 按内容
3. NewsItem: 外部 List 突变隔离（ctor 与 init setter 双路径）
4. NewsSource/NewsError 全部成员经 `Enum.IsDefined` 契约测试（对齐 ResultTests.cs:123 模式）
**验证方式**：
- `dotnet run --project tests/CoreTestsDriver` 全绿（新增 5-7 个 [Fact]，必须 [Fact]/[Theory]+InlineData——**禁用 MemberData/ClassData**，否则静默 skip）
- ImmutabilityTests 显式新增 per-type [Fact]（Is_Immutable_Record / 集合 Defensively_Copied / 默认空集 Never_Null / Equality+GetHashCode）
- 零上层域改动（Core 内零接线，不碰 App/Steam/Downloads）

#### C2 价格域原语（Domain/）
**交付物**：`Money`、`PriceSnapshot`、`PriceSource`（枚举）
**设计要点**：
- `Money`：`sealed record`，币种（ISO 4217 三字母代码，string 或更强类型 CurrencyCode）+ 数额（`decimal`，**禁用 double/float**）；ctor 校验币种非空/3 位、数额非负；手写 Equals/GetHashCode（对齐 GameInfo 风格）；**货币运算（换算、比较）不放 Core**——值对象只承载数值与币种，运算行为放上层
- `PriceSnapshot`：`sealed record`，Current(Money?) / HistoricalLow(Money?) / Change 变动标记 + `PriceSource`（Itad/LLM/Unknown）+ 时间戳（`DateTimeOffset`，强制 Utc——吸取 DownloadTask.cs:38 教训）+ 置信标记
- **与 research.md 落地形态对齐**（lead 22:5x 转发；research 建议 {value,currency,source:"ITAD"|"LLM:<model>",fetchedAt,confidence?}）：
  - source 的 `"LLM:<model>"` 形态用**强类型表达**：`PriceSource` 枚举（类型安全）+ 附加 `string? ModelName`（仅 LLM 来源有值），比裸字符串拼接更安全；徽章/颜色双编码与相对化时效为 UI 层（gui/sysfeat 消费），core 只保证枚举值可映射
  - **ITAD 值原样存**（ToS ②不得改数据）：不可变值对象天然满足；**LLM 字段只能叠加、来源独立标注、不得覆盖 ITAD 同名字段**（ToS ③）：PriceSnapshot 一个实例 = 单一来源的快照，混合来源时由上层组合两个快照（如 `PriceSnapshot(Itad)` + `PriceSnapshot(LLM, ModelName)`），类型层禁止"同字段异来源覆盖"
- **来源诚实标注契约写进值对象**：LLM 来源的字段在 UI 必须以"不确定"呈现——契约表达 = PriceSource 枚举 + 一个明确的 `IsAuthoritative`（或 Confident）布尔，使"LLM 幻觉不得呈现为确定事实"在类型层强制可辨
**验收判据**：
1. Money 不可变；负数数额被 ctor 拒绝；相等性按币种+数额
2. PriceSnapshot 所有必填字段非 null（来源+时间戳+置信）；时间戳 Kind==Utc
3. PriceSource/枚举契约测试（Enum.IsDefined 全量遍历）
**验证方式**：同 C1（CoreTestsDriver 全绿 + ImmutabilityTests per-type [Fact]）

#### C3 "当前游戏"会话原语（Domain/）
**交付物**：`CurrentGameContext` 契约 + 值对象
**设计要点**：
- `sealed record`，`AppId` 强类型承载（强 ID 而非裸 int）；不可变快照（AppId + 快照时刻 + 上次游戏持久化所需最小字段）
- **切换不变量**：Core 只定义契约（context 不可变 + 切换=生成新实例，旧实例自然失效），**不持有可变状态、不提供广播**——切换的广播/VM 重建/失效行为放 sysfeat 域（IA 重构跨域契约经 captain 转发）
**验收判据**：
1. CurrentGameContext 无 setter、无 mutable 静态；AppId 强类型（不接受裸 int 构造）
2. 切换测试：两次构造不同 AppId 得到两个独立实例，互不影响
**验证方式**：同 C1；另加一条"Core 不持有全局可变 current game 状态"的守护测试（反射扫 Core 程序集 assert 无 mutable 静态属性——可选，参考 C6）

#### C4 ImmutabilityTests 自动化通道（可选降本，Tests/）
**交付物**：反射扫描 [Fact]：扫 `Swdm2.Core` 程序集所有 `sealed record`，断言公共实例属性全部 init-only + 集合属性为 `IReadOnlyList<>`/`IReadOnlyCollection<>`
**动机**：现 ImmutabilityTests 纯手写 per-type，新类型不自动获得覆盖（2.1 新增 NewsItem/PriceSnapshot/CurrentGameContext 至少 3 个新类型）；30-50 行一次性投入
**验收判据**：
1. 新建一个 Core sealed record（含可变倾向的故意破坏副本）→ 自动测试在故意破坏时 fail、正常时 pass
2. 现有 7 个手写 [Fact] 全部保持通过（自动通道是补充不是替代；行为测试如防御拷贝仍需手写）
**验证方式**：CoreTestsDriver 全绿；故意破坏副本使测试红，恢复后绿（A/B 实证）

#### C5 已知债务修复批次（bug 归属：Core 域 bug 本域修）
按优先级，**每条独立小任务，禁止批量一次全改**：
- **C5-1（P0）AppId 负数漏洞**：ctor 守卫 `value != 0` → `value > 0`，与文档/TryParse 统一。验收：`new AppId(-1)` 抛 ArgumentException；现有 72 测全绿（StrongIdsTests 加负数拒绝 [Fact]）
- **C5-2（P0）DpapiCredentialStore JsonException 包装**：:108 裸抛 → 按本域"不吞异常/显式错误传播"铁律包装为明确领域错误。最小修复=包成 `CredentialStoreException`（保持现有异常契约）；如要求 Result 化错误传播，则需评估 `ICredentialStore` 接口演进（影响 GetPasswordAsync/SetPasswordAsync/DeleteAsync 全部签名+消费方，影响面大，单列评估，不在本任务内一并改）。验收：坏 JSON 顶层数组输入抛 CredentialStoreException 而非 JsonException；现有 9 测全绿 + 新增 1 测
- **C5-3（P1）CollectionDetails 测试补齐**：照 WorkshopItem 模式加 4-5 个 [Fact]（不可变/防御拷贝/相等性）。验收：ImmutabilityTests 覆盖全部 5 实体
- **C5-4（P1）DownloadTaskId 显式转换运算符**：补 `explicit operator Guid`，对齐其余三 ID。验收：StrongIdsTests 显式转换 round-trip [Fact]
- **C5-5（P2）IAsyncCache.cs:8 XML 注释转义损坏**：修复。验收：build -warnaserror 0-0（文档类警告不得出现）
- **C5-6（P1，captain 22:4x 指示追加）实体 init setter 绕防御拷贝评估+修复**：现状=ctor 内 `.ToArray()` 防御拷贝只守 ctor 路径，`new T{...}` / `with{...}` 经 init setter 注入的集合不拷贝（GameInfo.cs:16+26、WorkshopItem.cs:31+43、CollectionDetails.cs:15+21）。**第一步只做方案评估**（符合"计划先行"）：评估两条路线——①改用 record 原生 `with` 语义+init-only 集合属性（评估是否天然免疫）；②集合属性改私有 setter + 工厂方法统一拷贝。评估产出对比表（改动量/破坏现有 with 用法/测试影响）报 captain 认可后再修。验收（评估阶段）：对比表+推荐路线经 captain 认可；验收（修复阶段）：外部经 init setter 注入 List 后突变，领域实例不受污染（新增 [Fact] 守护）
**验证方式（所有 C5 子任务统一）**：
- `dotnet clean Swdm2.sln -v q` + `dotnet build Swdm2.sln -warnaserror` 必 0-0
- `cd swdm2; dotnet run --project tests/CoreTestsDriver` 全绿
- 按 SWDM 迭代流程：全量回归（Core+Downloads+Steam+Ui 四驱动）+ 讨论组三原则评审 + 版本号同步 + bug 复测两轮

#### C6（可选）AsyncCache 每实例默认 TTL + 持久化层评估（配合新闻/价格 TTL 分层）
**动机**：新闻/价格缓存时效与现有 300s 联想缓存不同；虽然 TTL 已是逐调用参数（消费方直接传长 TTL 成本为零），但每实例默认值可统一散落消费方的不一致风险。**research.md 2.6 参数表归属 core 域的行明确建议"AsyncCache 增加 TTL/持久化层"**（D10 离线缓存回落：启动先显缓存再后台刷新+TTL 兜底，同样依赖此原语）
**设计要点**：
- TTL 默认值：构造加 `TimeSpan? defaultTtl = null`（约 3 行，默认参数向后兼容）；现有 10 测试不受影响
- **持久化层（新增评估项）**：AsyncCache 现为纯内存（ConcurrentDictionary+惰性失效，无逐出）；新闻/价格的离线回落需要"启动先显缓存"。评估最小接口扩展（如可选持久化钩子或上层另建磁盘缓存层）——**先评估落点在哪一层（core 原语 vs 上层域组合）出建议报 captain，不直接实现**
- TTL 数值属**经验复验纪律**——交付前实测标定（先问"能否更短/更小"；research 建议 ITAD 缓存先问"能否更长"，新闻轮询起评 15-30min）
**验收判据**：现有 10 测全绿；未传 TTL 时使用默认值；传 TTL 时覆盖默认值；持久化层评估建议经 captain 认可
**验证方式**：CoreTestsDriver 全绿 + AsyncCacheTests 新增 2 测

### 与 2.1 议题的事实对照（未定论讨论项）

| 议题 | 事实结论（盘点得出） | 待定 |
|---|---|---|
| 新闻缓存 TTL | TTL 已是逐调用参数（AsyncCache.cs:25,48），长 TTL 成本=零；若要每实例默认值见 C6 | TTL 数值需实测标定 |
| 新闻请求代理 | ProxyMode 三态 + CustomProxyUrl([Url]) 对单代理 HTTP 够用；现有是单一全局 ProxyMode | 新闻端点是否需要独立代理配置（NewsOptions 候选）待 IA 定稿 |
| 新闻凭据 | ICredentialStore account→secret 二元组可承载任意 API key（多凭据共存已验证）；接口全为"密码"命名，无过期/用途 metadata | 匿名场景待 captain 定（Steam 域新闻源匿名可行性） |
| 新闻磁盘缓存路径 | 切口明确：PathService.cs:25-30 间加 NewsCacheDirectory => Path.Combine(Root,"news") + IPathService + EnsureDirectories + 测试照抄 PathServiceTests.cs:59-87 | 是否需要磁盘缓存（vs 纯内存）待定 |
| ImmutabilityTests 扩展 | 现为手写 per-type，无自动通道；新类型需显式加 5-7 个 [Fact]（C4 可降本） | C4 是否投入待 captain 定 |

### 执行边界声明

- 本草案所有任务**待 captain 认可后方可开发**（计划先行纪律）
- 本域只做不可变值对象 + 契约，行为一律放上层域；跨域协作出 captain 转发
- 落盘文件：本文件（`swdm2/docs/process/takeover_2.1/core.md`），只写不 commit
- 本轮产出：接手报告（现状/健康度/遗留问题/技术债）+ 2.1 计划草案（C1-C6，每条含验收判据 + 验证方式）

---

## 附：captain 认可记录（2026-10-08 22:4x）

1. **C1-C6 纳入 DEV_PLAN_2.1**：细节由 docs-lead 汇编时索引本文件；C2"价格来源枚举进类型层强制"= 用户诚实标注铁律的落地。
2. **4 处红旗 = 2.1 债务批次，归 core 域**（bug 归属制）：
   - ① AppId 负数放行 → C5-1，与 C1 的 NewsId 守卫统一为"**新类型不带债务**"原则（新 ID 一律 `> 0` 守卫）
   - ② CollectionDetails 零测试 → C5-3 补测
   - ③ init setter 绕防御拷贝 → 新增 C5-6，先评估（record 原生 with 语义 vs 私有 setter+工厂）报 captain 认可后再修
   - ④ Dpapi 裸 JsonException → C5-2，包装为明确领域错误（in 域处理）
3. **交接报告 4 条纠正**（Result 双参数 / 路径归属 / AsyncCache TTL 参数化 / Immutability 手写）已转 docs-lead 记入文档校对清单（docs 域资产，不派 core 域）。
4. 本轮仍只规划不修。

---

## 附：与 research.md 对齐记录（2026-10-08 23:0x）

lead 转发 research-lead 价格字段标注落地形态建议（{value,currency,source:"ITAD"|"LLM:<model>",fetchedAt,confidence?}+徽章+相对化时效+颜色双编码），已读 research.md 全文并对齐三点：

1. **C1 主键纠正**：新闻两通道主键形态不同（ISteamNews gid 数值字符串 vs store RSS guid URL 字符串）→ `NewsId` 以 string 承载（新建 string 强类型 ID 模板，不照抄 AppId 数值模板）；新闻零账号零 key（ISteamNews 匿名 200 + store RSS 匿名 200 实测）→ C1 不消费 ICredentialStore；NewsItem 补 feedlabel/来源字段（来源徽章承载，D6）。
2. **C2 落地形态对齐**：source 的 "LLM:<model>" 用强类型表达（PriceSource 枚举 + `string? ModelName`）；ITAD 值原样存（ToS ②，不可变值对象天然满足）；LLM 字段分立叠加不覆盖（ToS ③，单一实例=单一来源快照，混合来源由上层组合）；徽章/颜色双编码与相对化时效归 gui/sysfeat 消费层，core 只保证枚举可映射。
3. **C6 扩展**：research 2.6 参数表归属 core 域行明确建议"AsyncCache 增加 TTL/持久化层"→ C6 新增持久化层评估项（先评估落点 core 原语 vs 上层组合，报 captain，不直接实现）；D10 离线缓存回落（启动先显缓存再后台刷新+TTL 兜底）同样依赖此原语。

**分工边界确认**：core 域定义类型（Money/PriceSnapshot/PriceSource/NewsId/NewsItem/CurrentGameContext），sysfeat VM 消费，gui 视觉呈现。research.md 弯路嫌疑项（多区服比价表/SteamDB 数据源/降价提醒 OAuth）不进 core 域计划。
