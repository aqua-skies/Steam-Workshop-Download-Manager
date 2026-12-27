# SN-9 价格渠道设计文档（sn09_design）

- 状态：**修订 R1 版（实现中）**——leader 评审"有条件通过"（sn09_review.md），已按 §3 四条修订（R-A/R-B/R-C/R-D）+ §4 实现期约束修订；修订块以 【R1】 标注
- 子域：新增 `swdm2/src/Swdm2.Steam/Prices/`（唯一可改）；测试落 `swdm2/tests/Swdm2.Steam.Tests/Prices/`
- 真源纪律：DTO 一律以 core 已交付 C2 实现为真源；`steam-net.md §2.4.3` 草案中与 core 冲突的字段名**全部作废**（见 §0.2）
- 证据基线：真实 key 实测 `docs/process/wave_2.1/itad_probe_01.txt`（01:3x）+ 限流双探 `itad_ratelimit_02.txt`/`_03.txt`，摘要 `steamnet_v2_report_01.md`
- baseline 守护：Steam 测试 174/0、build 0-0，本设计落地不得回归；新测试禁 MemberData/ClassData（CoreTestsDriver 静默 skip 教训），一律 `[Theory]+InlineData`

---

## 0. 真源核对与差异说明（先立基）

### 0.1 core C2 已交付实测签名（只读引用，本设计不改 core）

| 类型 | 路径 | 实测签名要点 |
|---|---|---|
| `Money` | `swdm2/src/Swdm2.Core/Domain/Money.cs`（record 声明 :10，**主构造 :34**【R1 行引用勘误】） | `sealed record`；`Amount`(decimal，init 校验**非负**，负数抛 ArgumentException)；`Currency`(string，**必须 3 位非空**=ISO 4217)；主构造 `Money(decimal amount, string currency)`；`ToString()` 不变量文化 |
| `PriceSource` | `Domain/PriceSource.cs:8` | `enum { Itad, LLM, Unknown }` |
| `PriceSnapshot` | `Domain/PriceSnapshot.cs`（record 声明 :27，**主构造 :80**【R1 行引用勘误】） | `sealed record`；主构造 `PriceSnapshot(PriceSource source, DateTimeOffset fetchedAt, bool isAuthoritative)`；属性 `Source`/`Current`(Money?)/`HistoricalLow`(Money?)/`Change`(PriceChange)/`FetchedAt`(**Offset 必须为零=强制 UTC**，`PriceSnapshot.cs:50-57`)/`IsAuthoritative`(bool)/`ModelName`(string?，**仅 LLM 来源可携带**，非 LLM 设非空抛异常，`:71-77`) |
| `PriceChange` | `Domain/PriceSnapshot.cs:6` | `enum { None, Increased, Decreased, Steady }` |

core 结果模型：`Result<T, TErr> where TErr : struct, Enum`（`Results/Result.cs:9`，Ok/Fail/Map/Bind/Match/MapError/GetValueOrThrow，**错误枚举无消息载荷，UI 文案在消费者侧**）。core 错误枚举现有 `SteamError`(14 成员，其中含 `None`=预留默认值、业务禁用)/`DownloadError`(10 成员)。

### 0.2 任务书/草案字段作废表（差异处置，**必须先看清再评审**）

任务书与 `steam-net.md §2.4.3` 草案列举的下列字段/枚举在 core 中**不存在**（`grep PriceVerification|PriceConfidence` 全 src 零命中）。按"以 core 实现为准"纪律，处置如下：

| 草案字段 | core 实况 | 本设计处置 |
|---|---|---|
| `PriceVerification{Verified,Unverified,StalePendingRecheck}` | 不存在；core 用 `IsAuthoritative`(bool) | **不引入**。ITAD→`IsAuthoritative=true`；LLM→`IsAuthoritative=false`（`PriceSnapshot.cs:59-64` 注释即此契约）。`StalePendingRecheck`（缓存过期复验中保留旧值）= 缓存层语义，落 `IPriceCache` 的 `IsStale` 标记（§7.3），不进 core |
| `PriceConfidence{High,Medium,Low,None}` | 不存在 | core 层不引入；LLM 自报置信保留在子域 `LlmPriceCandidate.Confidence`（解析层消费：`None→判失败`，§6.4），映射到 core 时**只产 `IsAuthoritative=false`** |
| `string? ModelName` | **已存在**（`"LLM:<model>"` 的 model 部分，仅 LLM 可携带，守卫在 `:71-77`） | 直接使用；UI 呈现 `LLM:<model>` 字样 |
| `ShopRef(int Id,string Name)` / `PriceChange(Money Delta,double? CutPercent,…)` / `SourceNote` / `ItadGameId` / `Title` / 各 `*AsOf` | 不存在（core 快照只有 7 字段） | 一律不进 core；商店名/折扣率/affiliate 链接等伴生数据落子域 `ItadPriceContext`（§3.2，**含 R-C 增加的有效 country/currency+回退标记字段**），与 `PriceSnapshot` 组合成 `PriceBundle`；涨跌**金额**展示由 UI 用两个快照自行计算（core 只给方向枚举 `Change`） |

> 注意：`steamnet_v2_report_01.md` §①及任务书原文仍写"消费 core 的 PriceVerification/PriceConfidence"，与 core 实现不符——本设计以 core 实测为准。**此项请 steamnet-lead-v2 评审时优先确认。**

---

## 1. 模块结构

```
swdm2/src/Swdm2.Steam/Prices/                ← 唯一新增产品命名空间（不碰任何现有子域）
├── ItadKey/      ITAD key 源（%LOCALAPPDATA%\SWDM\itad.key 运行时读取，绝不落盘/回显）
├── Rate/         ITAD 自营限流门（令牌桶 + 429 Retry-After 服从）
├── Itad/         ITAD 新路径客户端（lookup 桥 + overview/v2 + history/v2）
├── Llm/          OpenAI 兼容 LLM 价格适配器（三空位配置 + prompt 三铁律 + 解析校验 + ±50% 离群丢弃）
├── Cache/        价格缓存（现价 10min / 史低 24h / LLM ≤1h + stale-while-revalidate 包装）
└── Router/       PriceChannelRouter（纯网络侧裁决：ITAD 主 → LLM 兜底 → 只叠加不覆盖 → 双失败合并）
```

分层依赖（自下而上）：`Core(C2 DTO/Result/IAsyncCache/ICredentialStore)` → `Resilience(ITimeProvider/ICircuitBreaker/IThrottler)` → `Prices` 各子模块 → `Router` → UI/sysfeat 消费者。Prices **不依赖** Workshop/Community/News/Downloads，不反向引用 App。

## 2. 文件清单

### 2.1 产品代码（评审通过后才写）

| 文件 | 职责 | 关键签名见 |
|---|---|---|
| `Prices/ItadKey/IItadKeySource.cs` | key 源契约 + 空实现（缺 key=未配置） | §3.6 |
| `Prices/ItadKey/ItadKeyFileSource.cs` | 读 `%LOCALAPPDATA%\SWDM\itad.key`（缺失/空→null；只内存传递，只以 `ITAD-API-Key` 头发送） | §10 |
| `Prices/Rate/IItadRateGate.cs` | 限流门契约 | §3.6 |
| `Prices/Rate/TokenBucketRateGate.cs` | 令牌桶：容量 6**0 发/5min**、补充 1 发/5s、429 服从 `Retry-After`（min(ra,300s) 封顶）；`ITimeProvider` 假钟注入 | §8 |
| `Prices/Itad/IItadLookupClient.cs` | AppId→ITAD uuid 桥（匿名 POST `/lookup/id/shop/61/v1`） | §3.3 |
| `Prices/Itad/ItadLookupClient.cs` | 实现 + 7 天缓存 | §4.1 §7 |
| `Prices/Itad/IItadPriceClient.cs` | overview/v2 + history/v2 契约 | §3.3 |
| `Prices/Itad/ItadPriceClient.cs` | POST 裸 JSON 数组 + country query；GET history；403 立即失败不重试；429 服从限流门；欧洲时区时间戳→UTC 归一化；`amountInt`/100 优先建 `Money` | §4 |
| `Prices/Itad/ItadDtos.cs` | 私有 response record（`ItadOverviewResponse`/`ItadPriceEntry`/`ItadShopRef`/`ItadMoneyPayload`/`ItadHistoryEntry`，仅反序列化用） | §4.2 |
| `Prices/Llm/LlmPriceOptions.cs` | `BaseUrl`/`ModelId`/`ApiKey` **三空位**（用户自填；三空位任一空=禁用该渠道；**禁预置任何端点/密钥**；`ApiKey` 内存持有，持久化走 `ICredentialStore`） | §6.1 §10 |
| `Prices/Llm/ILlmPriceChannel.cs` | LLM 渠道契约 | §3.4 |
| `Prices/Llm/LlmPriceChannel.cs` | `/v1/chat/completions`（temperature:0 + `response_format` json_object；超时初值 90s 待复验）；prompt 三铁律；解析→schema 校验→`LlmPriceCandidate`；±50% 离群丢弃（不重试）；拒答→显式错误 | §6 |
| `Prices/Llm/LlmPriceDtos.cs` | 请求/响应/候选 record（`LlmChatRequest`/`LlmChatResponse`/`LlmPriceCandidate`/`LlmPriceFact`） | §6.3 |
| `Prices/Cache/IPriceCache.cs` + `PriceCache.cs` | 分档 TTL + stale 包装 core `IAsyncCache<string, PriceSnapshot>` | §7 |
| `Prices/Router/PriceError.cs` | 子域错误枚举（见 §5 矩阵） | §3.2 |
| `Prices/Router/PriceBundle.cs` | `PriceSnapshot` + 可选 `ItadPriceContext` | §3.2 |
| `Prices/Router/ItadPriceContext.cs` | 伴生数据 record（shop 名/cut/affiliate URL/采样时间，**原样存不改**） | §3.2 §11 |
| `Prices/Router/IPriceChannelRouter.cs` + `PriceChannelRouter.cs` | 裁决序 ①-④ | §5 |

装配（`src/Swdm2.App/Boot/AppHost.cs` 接线）**属 sysfeat 域**，本设计只给契约并经 captain 对账（§12）；Prices 子域内不写装配代码（`AppHost.cs:91 Start()` 现有模式：Options 节绑定→共享 `SharedThrottler`/`SharedCircuitBreaker`（独立 bucket=`itad`）→构造客户端→挂静态属性）。

### 2.2 测试（`tests/Swdm2.Steam.Tests/Prices/`，全部 `[Theory]+InlineData`，`[Fact]`）

| 测试文件 | 覆盖 | 用例数（目标） |
|---|---|---|
| `RouterTests.cs` | 裁决序①key→ITAD 主；②403/网络/429 耗尽→LLM 兜底（403 不重试直降级）；③LLM 只叠加不覆盖（ITAD 字段不被覆盖）；④双失败→`PriceError.BothFailed` | ~10 |
| `ItadPriceClientTests.cs` | 请求形态（country 走 query、body=裸数组、`{gids:[…]}` 对象→400 即客户端构造正确）；403 Missing api key→`KeyNotConfigured` 且**调用计数=1**（不重试）；429+`Retry-After`→服从门暂停；`+02:00` 时间戳→`FetchedAt.Offset==Zero`；`amountInt=3600`→`Money.Amount==36m`；gids>200 拒绝拆批 | ~12 |
| `ItadLookupClientTests.cs` | `["app/4000"]` body；uuid 缓存命中（请求计数=1）；游戏未收录→NotFound 分支 | ~4 |
| `LlmPriceChannelTests.cs` | 三空位留空→禁用+`PriceError.LlmNotConfigured`；请求体含 temperature:0 与 json_object；prompt 三铁律文本（sources/知识截止/unknown 禁推断）；schema 校验失败→错误；拒答→`PriceError.LlmRefused`；finish_reason 非 stop→降置信但不出 Verified | ~10 |
| `OutlierDiscardTests.cs` | ±50% 离群四例 + 丢弃不重试（见 §9） | 5+ |
| `TokenBucketRateGateTests.cs` | 60 发内全放行；第 61 发→`RateLimited`；假钟推进 5s 恢复 1 发；429 `Retry-After=203s`→门暂停至 min(ra,300s) | ~6 |
| `PriceCacheTests.cs` | 现价 10min/史低 24h/LLM 1h 三档 TTL；过期 `IsStale=true` 且返回旧值；single-flight（core `AsyncCache` 语义复验）；深拷贝出口（改返回值不污染缓存） | ~8 |
| `ItadKeyFileSourceTests.cs` | 文件缺失→null；内容空白→null；正常→读取且**不出现在任何日志/返回值** | ~4 |

目标新增 ≈ 60 测试， Steam 域 174→~234（0 回归；终值以实现期计）。

## 3. 契约签名（评审粒度）

### 3.1 core 真源（引用不改）
见 §0.1。`Money`、`PriceSnapshot`、`PriceSource`、`PriceChange`、`Result<T,TErr>`、`IAsyncCache<TKey,TValue>`（`Core/Caching/IAsyncCache.cs:9`，`GetOrAddAsync(key, factory, ttl, ct)→Task<TValue?>`，TTL 逐调用参数、深拷贝出口、single-flight）、`ICredentialStore`（DPAPI CurrentUser，`credentials.bin`）。

### 3.2 子域 DTO

```csharp
namespace Swdm2.Steam.Prices;

/// <summary>价格渠道错误码（子域；消息组装在消费者侧，core 风格——无载荷枚举）。
/// 【R1】删除 None：成功一律走 Result.Ok（PriceError.None 是误用脚枪——反序列化兜底由消费者判 IsOk，不需要占位码）。</summary>
public enum PriceError
{
    KeyNotConfigured,     // itad.key 缺失/空 或 403 Missing api key → 立即失败、不重试、不退避、引导填 key
    LlmNotConfigured,     // LLM 三空位任一为空 = 显式禁用 + 标注"未配置·不可用"
    InvalidConfiguration, // LLM BaseUrl 非法 / 选项数值越界
    NotFound,             // lookup 未收录该 AppId
    Network,              // 网络层不可达（DNS/TCP/代理）
    Timeout,
    RateLimited,          // ITAD 429 耗尽（自营门或服务端）
    Deserialization,      // 响应解析/ schema 校验失败
    LlmRefused,           // 模型拒答（安全策略等）→ Result 显式错误，不吞
    LlmOutlierDiscarded,  // ±50% 离群被丢弃（不重试；转兜底/失败）
    BothFailed,           // 双渠道失败 → 消费者按 t68 模式合并呈现（§5 矩阵）
    Cancelled,
}

/// <summary>路由输出：core 快照（真源 DTO）+ ITAD 伴生上下文（可选，子域）。</summary>
public sealed record PriceBundle(PriceSnapshot Snapshot, ItadPriceContext? ItadContext);

/// <summary>ITAD 伴生数据（不进 core；ToS②原样存，不改值）。
/// 【R1·R-C】增加有效 country/currency + 回退标记：币种回退（CN→US）的"显式标注"载体，
/// 满足 DEV_PLAN §5"字段来源标注可测"验收点（缺标注=failure）。</summary>
public sealed record ItadPriceContext(
    int ShopId,                    // current.shop.id（Steam=61；探测样本 GreenManGaming=36）
    string ShopName,               // current.shop.name
    decimal? CutPercent,           // current.cut（0..100）
    Uri? Url,                      // affiliate 链接（原样透传给 UI，不改写）
    DateTimeOffset? CurrentAsOf,   // current.timestamp（已归一化 UTC）
    string EffectiveCountry,       // 【R-C】实际生效的 country query（常态 "CN"；回退后 "US"）
    string EffectiveCurrency,      // 【R-C】响应实际币种（常态 "CNY"；回退后 "USD"；字段级来源标注可测断言点）
    bool CurrencyFallback);       // 【R-C】是否发生币种回退（true=响应币种≠期望→已回退 US；UI 醒目标注"币种已回退"）

/// <summary>LLM 解析候选（子域内部；置信只在本层消费）。</summary>
public sealed record LlmPriceCandidate(
    Money? Current, Money? HistoricalLow,
    LlmConfidence Confidence,          // None→整体判失败（草案 §2.4.3 规则保留）
    IReadOnlyList<string> Sources,     // prompt 三铁律③必带
    DateTimeOffset? KnowledgeCutoff);
public enum LlmConfidence { High, Medium, Low, None }
```

### 3.3 ITAD 客户端契约

```csharp
public interface IItadLookupClient
{
    /// <summary>AppId→ITAD uuid（匿名 POST /lookup/id/shop/61/v1，body=["app/<id>"]）；7 天缓存。</summary>
    Task<Result<string, PriceError>> ResolveUuidAsync(AppId appId, CancellationToken ct = default);
}

public interface IItadPriceClient
{
    /// <summary>overview/v2：POST 裸 JSON 数组（uuid 列表，≤200），country 走 query 参数。</summary>
    Task<Result<PriceBundle, PriceError>> GetOverviewAsync(
        IReadOnlyList<string> itadIds, string country = "CN", CancellationToken ct = default);

    /// <summary>history/v2：GET，必需 id=<uuid>，since=完整 ISO8601 带时间（默认取最近 30 天）。</summary>
    Task<Result<IReadOnlyList<ItadHistoryEntry>, PriceError>> GetHistoryAsync(
        string itadId, DateTimeOffset since, string country = "CN", CancellationToken ct = default);
}

/// <summary>价格变动流水（history/v2 条目；归一化 UTC）。</summary>
public sealed record ItadHistoryEntry(DateTimeOffset Timestamp, int ShopId, string ShopName, Money Deal, Money? Regular, decimal? Cut);
```

### 3.4 LLM 适配器契约

```csharp
public interface ILlmPriceChannel
{
    /// <summary>是否启用（三空位全填才启用；留空=未配置·不可用）。</summary>
    bool IsConfigured { get; }

    /// <summary>取价；baseline=ITAD 常规价（有则做 ±50% 离群判定，无则跳过判定，见 §6.5）。</summary>
    Task<Result<PriceSnapshot, PriceError>> GetPriceAsync(
        AppId appId, string? title, Money? baselineRegular, CancellationToken ct = default);
}
```

### 3.5 Router 契约

```csharp
public interface IPriceChannelRouter
{
    /// <summary>裁决序见 §5。输出 core 真源快照（Source/IsAuthoritative/ModelName 由渠道填充）。</summary>
    Task<Result<PriceBundle, PriceError>> GetSnapshotAsync(
        AppId appId, string? title, CancellationToken ct = default);
}
```

### 3.6 限流 / key / 缓存契约

```csharp
public interface IItadKeySource { string? TryGetKey(); }   // 缺失=未配置（null），不抛

public interface IItadRateGate
{
    /// <summary>获取一发配额；秒级令牌桶 + 窗口配额 + 429 服从。</summary>
    Task<Result<bool, PriceError>> AcquireAsync(CancellationToken ct = default);
    /// <summary>服务端 429 通知（Retry-After 秒数）→ 门暂停 min(ra, Cap)。</summary>
    void NotifyRateLimited(int retryAfterSeconds);
}

public interface IPriceCache
{
    /// <summary>按档取/存；过期=后台刷新并返回旧值（IsStale=true，StalePendingRecheck 语义的子域落地）。</summary>
    Task<Result<PriceSnapshot, PriceError>> GetSnapshotAsync(
        string cacheKey, PriceCacheKind kind, Func<CancellationToken, Task<Result<PriceSnapshot, PriceError>>> factory, CancellationToken ct = default);
    Task<PriceCacheEntry?> TryGetStaleAsync(string cacheKey, CancellationToken ct = default); // 供 UI 醒目旧值
}
public enum PriceCacheKind { Current, HistoricalLow, Llm }
public sealed record PriceCacheEntry(PriceSnapshot Snapshot, bool IsStale);
```

## 4. ITAD 请求形态（实测确证，`itad_probe_01.txt` 为原始证据）

### 4.1 lookup 桥（AppId→uuid）
- `POST https://api.isthereanydeal.com/lookup/id/shop/61/v1`，body=**裸 JSON 数组** `["app/4000"]`（Steam=61）；**匿名可用**（403 族不适用此端点）。
- 响应=uuid 数组（与请求序对应）；未收录→空/404→`PriceError.NotFound`→Router 转 LLM 兜底。
- 缓存：appid→uuid **7 天**（§2.4.1 初值，待复验）。

### 4.2 overview/v2（价格主端点）
- `POST https://api.isthereanydeal.com/games/overview/v2`
- **country 走 query 参数**（`?country=CN`）；body=**裸 JSON 数组** `["<uuid>",…]`，**gids≤200**。`{gids:[…]}` 对象包装会被 **400** 拒（`"Request body must be non-empty JSON array of game IDs"`）——客户端构造即正确性的测试断言点。
- 鉴权：header `ITAD-API-Key`（推荐，§2.4.1）——**只从 `IItadKeySource` 取，内存传递，永不落盘/回显/入日志**。
- 响应形状（实测样本，app/4000）：`prices[].{id, current:{shop{id,name}, price:{amount, amountInt, currency}, regular:{…}, cut, voucher, flag, drm[], platforms[], timestamp, expiry, url}, lowest:{shop, price, regular, cut, timestamp}, bundled, urls}`。
- 币种：**country=CN→CNY、country=US→USD 已实测验证**。策略=**CN→CNY 主用**；响应币种≠期望才回退 `country=US`+**显式标注**（标注经 `ItadPriceContext` 的 `EffectiveCountry`/`EffectiveCurrency`/`CurrencyFallback` 三字段【R-C】，UI 呈现，不设 SourceNote 字段）。【R1·R-C 落地细则】回退=**逐响应自动一次**：首请求 `country=CN`，若 `prices[].current.price.currency != "CNY"`（个别游戏区域定价缺失时）则以 `country=US` 重试一次（消耗一发限流配额，属正常网络开销）；重试响应币种为 `USD`→采用并标 `CurrencyFallback=true, EffectiveCountry="US", EffectiveCurrency="USD"`；仍不匹配→采用响应实际币种（`EffectiveCurrency`=实际值，`CurrencyFallback=true`， honesty 标注）。常态（CN→CNY）`CurrencyFallback=false`。
- 映射：`Money` 优先 `amountInt/100m`（整数分精确；`amount` 为浮点字符串作交叉校验，不一致从 `amountInt`）；`Currency` 取 `payload.currency`（3 位大写，经 core 校验）。`current.price`→`Current`；`lowest.price`→`HistoricalLow`；`current.timestamp`（如 `2026-08-20T01:57:22+02:00`，欧洲时区偏移 ISO）→`DateTimeOffset.Parse(...).ToUniversaltime()`→`FetchedAt`（core 强制 Offset==Zero，`PriceSnapshot.cs:50-57`）。落库一律 UTC。
- 超长 gids：>200 客户端**拒绝**（`InvalidConfiguration`，不做隐式拆批——批语义=一次一快照，拆批改变归属）。

### 4.3 history/v2（价格变动）
- `GET /games/history/v2`：必需参数 `id=<uuid>`（`game_id`/`gid` 均 **400** `"Missing required parameter 'id'"`）；`since` **完整 ISO8601 带时间**（纯日期/unix 秒均 **400** `"Invalid 'since' format"`；正确例 `2026-09-09T17:41:39Z`）；`country` 走 query。
- 响应=数组 `[{timestamp, shop{id,name}, deal{price{amount, amountInt, currency}, regular, cut}}]`（实测 5 条样本，CNY）。
- 用途：取最近两笔流水（按 timestamp 倒序）算方向填 `PriceSnapshot.Change`（Increased/Decreased/Steady；core 只有方向枚举，差价金额由 UI 自算）。默认 since=now-30d。

### 4.4 key/403/429 处理
- **403 `Missing api key`**：`PriceError.KeyNotConfigured`，**立即失败、不重试、不退避**，Router 直接降级 LLM 或（LLM 也未配置）引导用户填 key（§5 矩阵行 R2）。
- **429**：带 `Retry-After`（实测 203s/199s）。客户端→`IItadRateGate.NotifyRateLimited(ra)`，门暂停 `min(ra, 300s)`（cap 防异常值），期间所有请求直接 `RateLimited` 不发网络。
- 限流**key 维度非 IP**（实测两轮真实 key 互证）。

## 5. 降级/兜底矩阵（PriceChannelRouter 裁决序）

裁决序（纯网络侧，§2.4.3 路由草案保留、DTO 部分以 core 为准）：
**①** key 已配置 → ITAD 主；**②** ITAD 403/网络故障/429 耗尽 → LLM 兜底（**403 不重试直接降级**）；**③** LLM 仅补 ITAD 缺字段、**只叠加不覆盖**；**④** 双失败 → 合并错误消息。

| # | 条件（按序短路） | 主渠道动作 | LLM 动作 | 最终 `PriceError` | 快照组合 | UI 呈现建议（供 gui 域，非本域决定） |
|---|---|---|---|---|---|---|
| R1 | key 配置 + ITAD 200 | 填 `Source=Itad, IsAuthoritative=true` | 不调用（省配额/成本） | — | ITAD 当前+史低+Change | 确定价（ITAD 标注+链接） |
| R2 | key 未配置 / 403 Missing api key | **立即失败不重试**（计数=1） | 启用则兜底；未启用=`LlmNotConfigured` | `KeyNotConfigured`/`LlmNotConfigured` | LLM 单独（启用时） | "填 key"引导 或 "LLM 参考价（不确定）" |
| R3 | ITAD 网络故障/超时/429 耗尽 | 失败（熔断计数） | 兜底 | 见 R5 | LLM 叠加（若 ITAD 部分有值则不覆盖） | LLM 降级阶梯（gui 域三级） |
| R4 | ITAD 200 + LLM 也有值 | — | **仅补 core 快照里 ITAD 未有的金额字段**（Current/HistoricalLow 之一为 null 时）；已有字段**不覆盖**；ModelName/IsAuthoritative 随 LLM 快照独立标注 | — | 叠加（ToS③） | 字段级来源标注 |
| R5 | 双失败（含 R3+LLM 失败/拒答/离群） | 失败码 e1 | 失败码 e2 | `BothFailed` | 无快照 | **t68 模式合并消息**：`$"价格信息不可用：ITAD {e1}；LLM {e2}"`（消费者侧拼接，§5.1） |
| R6 | LLM 离群（±50% 外） | — | 丢弃该次结果（**不重试**），记 `LlmOutlierDiscarded` | 叠加失败或丢弃后按 R2-R5 走 | — | "LLM 数据异常已忽略" |
| R7 | 用户取消 | — | — | `Cancelled` | — | 取消态 |

合并消息落点说明（t68）：`ModDetailPageViewModel.cs:232` 的模式为 UI 侧拼接两渠道 `Result.Error`（`$"详情加载失败：API {apiResult.Error}；社区回退 {communityResult.Error}"`）。PriceChannelRouter 网络侧输出 `PriceError` 码（core 风格无载荷），**双失败合并消息由消费者按 `BothFailed`+固定文案模板组装**（两渠道细分错误码同时进日志，走 `RegexRedactionPolicy` 脱敏）。这样守"网络侧只产带标注 DTO、展示策略归 gui 域"边界（§2.4.3 末句）。

## 6. LLM 适配器（OpenAI 兼容唯一形态）

### 6.1 配置（三空位，用户自填）
`LlmPriceOptions{string? BaseUrl, string? ModelId, string? ApiKey}`——**禁预置任何端点/密钥**（密钥纪律）。三空位**任一空=渠道禁用**，`IsConfigured=false`，UI 显式标注"未配置·不可用"。`BaseUrl` 形态=OpenAI 兼容根（如 `http://127.0.0.1:11434/v1` 用户自填示例，**代码不含默认值**）。`ApiKey` 持久化走 core `ICredentialStore`（DPAPI CurrentUser，`credentials.bin`）——**禁入 config.json**（JSON 文件可上传 GitHub，密钥纪律红线）；`BaseUrl`/`ModelId` 非密钥可入 Options 节。超时初值 90s（含冷启动，待复验）。

### 6.2 请求
`POST {BaseUrl}/chat/completions`：`temperature:0`、`response_format:"json_object"`（不支持 json_object 的兼容服务端→降级为普通响应+严格 JSON 提取，**显式日志**）；`Authorization: Bearer <ApiKey>`（内存，不落盘）。CancellationToken 全链路传播。

### 6.3 Prompt 三铁律（写进系统消息，客户端可测断言存在）
1. 只陈述可验证的事实数值，必须带币种；2. 不知道输出 `"unknown"`，**禁止推断补全**；3. 必带 `sources`（来源列表）与 `knowledge_cutoff`（知识截止）。注入**当前日期**（禁凭空日期）+ 目标游戏名/AppId + 输出 schema 契约（Current/HistoricalLow/Confidence/Sources 的 JSON 样例）。

### 6.4 解析链
JSON mode→（不支持时）平衡块提取→schema 校验（缺字段/类型错/越界=`Deserialization`）→`finish_reason` 非 stop→降置信（但**永不升**）→`LlmPriceCandidate`（`Confidence.None`→整体判失败，草案规则保留）→映射 `PriceSnapshot(Source=LLM, IsAuthoritative=**false**, ModelId→ModelName, FetchedAt=DateTimeOffset.UtcNow)`。**铁门：LLM 永不出 `IsAuthoritative=true`**（core `IsAuthoritative` 注释契约）。拒答（安全拒/空内容）→`PriceError.LlmRefused` 显式错误，**不吞异常不用"合理数值"填充**。

### 6.5 ±50% 离群交叉校验
- 有基准（ITAD `regular` 或历史流水均值）：LLM 现价 ∈ [0.5×, 1.5×] 基准 → 展示为"参考价"（Unverified）；**区间外→直接丢弃，不重试**（任务书口径；丢弃即诚实）。
- **无基准**（ITAD 完全无数据，LLM 是唯一来源）：跳过判定，仍展示但 `IsAuthoritative=false`——理由：LLM 是唯一来源时丢弃=无数据可用，与"字段来源诚实标注"的呈现策略（Unverified 已覆盖不确定性）一致，不丢失用户可见性。**此项请评审确认。**

## 7. 缓存 TTL（待复验初值）

| 档 | 键 | TTL 初值 | 依据/理由 |
|---|---|---|---|
| appid→uuid | `itad:uuid:{appid}` | **7 天** | §2.4.1；uuid 稳定，待复验 |
| 现价 | `price:current:{appid}` | **10 分钟** | 价格定位=参考非交易；UI 配手动刷新（按键有效性纪律） |
| 史低 | `price:low:{appid}` | **24 小时** | 与现价**分离缓存**（§2.4.1） |
| LLM | `price:llm:{appid}` | **≤1 小时**（默认 1h） | LLM 成本+不确定性 |

### 7.1 实现与旁路状态（R-A/R-B 落地）

实现【R1·R-A/R-B 重写】：

- **R-A（失败信道）**：core `IAsyncCache.GetOrAddAsync(key, factory, ttl, ct)` 的工厂签名是 `Func<CancellationToken, Task<TValue>>`（TValue:class）**不承载 Result**；core `AsyncCache` 还会把工厂返回的 `null` **负缓存**（`AsyncCache.cs:47` 注释）直到 TTL 到期。故：
  - `ItadLookupClient`（uuid 缓存，core `IAsyncCache<string,string>`）：**失败经工厂抛 `PriceCacheFactoryException`（子域内部异常，承载 PriceError 码）传播且不缓存**；包装层出口 catch 该异常转回 `Result<string, PriceError>`。成功（uuid）才经 core 缓存（TTL 7 天、真实钟足够、无假钟需求）。
  - `PriceCache`（快照缓存）：core 工厂内部把渠道 `Result.Fail` 映射为同一 `PriceCacheFactoryException` 抛出 → core 不缓存失败 → 出口转回 `Result<PriceSnapshot, PriceError>`；**只有 Ok 值落缓存**。core 深拷贝出口（JSON 往返，`AsyncCache.cs:75-76`）保留。
- **R-B（stale 旁路状态）**：core 缓存过期即视为未命中（无 peek；且 core TTL 判定用真实 `DateTimeOffset.UtcNow`，无假钟 seam —— `AsyncCache.cs:61`）。故 `PriceCache` **子域自持** `ConcurrentDictionary<string, PriceSideEntry>` 旁路（`PriceSideEntry{Snapshot, ExpiryUtc, SemaphoreSlim single-flight 锁}`）：
  - **归属**=`Prices/Cache/PriceCache.cs`（本子域，不碰 core）；
  - **TTL 判定用注入的 `ITimeProvider`**（生产=SystemTimeProvider，测试=假钟推进即过期——可测性保证）；
  - **清理**=覆盖写（刷新成功替换 entry）+ 键空间=appid→快照（量级≈游戏数，进程内常驻，不做扫描式清理；`Clear()` 供测试）。
  - 语义（StalePendingRecheck 落地）：旁路命中且未过期→Ok（IsStale=false）；**旁路过期→后台 fire-and-forget 刷新（single-flight：`ConcurrentDictionary<string,Task>` 记录在途刷新，不重复发起），同步立即返回旧值+IsStale=true**；无旁路记录（首次）→同步 await factory（必须拿到首值）；factory 失败→旧值存在则 Ok(旧值, IsStale=true)，否则 Fail。刷新异常不吞（旁路记 LastRefreshFailed，下次调用重试刷新）。
  - 供测试观察：`internal Task? GetPendingRefreshTask(string key)`——后台刷新任务可 await（避免未观察异常与测试 flake）。
  - 深拷贝出口：`PriceSnapshot`/`Money` 全为不可变 record（init-only 字段图无 mutator）→ 旁路出口用 `with {}` 成员级克隆（对不可变 record 等价深拷贝，零反射零 JSON，满足 C5 精神）。

## 8. 限流保守初值（实测标定，非官方文档值）

实测两轮独立（串行 ~1rps，真实 key，POST overview/v2）：
- probe_02（01:45）：**首个 429 在第 137 次**，`Retry-After=203s`；
- probe_03（01:50，fresh window）：**第 100 次**，`Retry-After=199s`。

**实测天花板 ≈100 请求/窗口（窗口≈200-300s），官方文档"1000/5min"差 10 倍**。按"能否更小"优先答=必须更小：

| 参数 | 初值 | 余量/理由 |
|---|---|---|
| 令牌桶容量 | **60 发/5min** | 【R1·R-D】余量 **1.67×–2.5×**：窗口实长 200-300s 未定（60 vs 100/窗口=1.67×；若窗口 200s 则服务端 5min 等效容许≈150=2.5×），随真实使用标定 |
| 补充速率 | **1 发/5s** | 串行场景足够（价格查询非高频） |
| 429 服从 | `min(Retry-After, 300s)` | 实测 ra≈200s；cap 防异常值 |
| 403 Missing api key | 不重试不退避立即失败 | §4.4 |
| 限流维度 | **key 维度**（非 IP） | 实测两轮同 key 互证 |
| 熔断 | 复用 `ICircuitBreaker`，bucket=`"itad"`（成员表已核验：`IsOpen(string)`/`RecordSuccess(string)`/`RecordFailure(string)`，`Throttler.cs:20-30`；实现 `CircuitBreaker :134`；阈值 5/冷却 60s=现有 `SteamOptions` 默认，⚠️待重标定） | 【R1】`ResiliencePipeline.ExecuteAsync`（`Throttler.cs:209`）绑定 `Result<T, SteamError>`，PriceError 无法直接复用 → 子域内自写轻量门面 `PriceResilience`：调 breaker 三成员（`IsOpen("itad")` 开态直接 `Fail(RateLimited)` 不发请求；成功 `RecordSuccess`；失败按下表计不计）。**403/KeyNotConfigured/NotFound 等业务失败不计熔断**；Network/Timeout/RateLimited/Deserialization 计入 |

令牌桶 vs 现有 `Throttler`：`Throttler`（`Resilience/Throttler.cs:72`）=最小间隔模式（同 bucket 串行），**不防窗口总量**；故 ITAD 用子域 `TokenBucketRateGate`（容量+补充双参数），`ITimeProvider` 假钟注入可测。向 Resilience 复用的是 `ITimeProvider`/`ICircuitBreaker`/`IRedactionPolicy`，不碰其源码。
**SN-6 依赖**：`Retry-After` 参数化解析归 sn-workshop-dev（Resilience 域）；本设计在 `TokenBucketRateGate.NotifyRateLimited` 消费解析结果，过渡期内部最小解析（int 秒数，clamp [0,300]），SN-6 落地后改接线（经 steamnet-lead-v2 协调，不出本子域）。

## 9. 离群丢弃单测设计（`OutlierDiscardTests.cs`，`[Theory]+InlineData`）

| 用例 |InlineData| 期望 |
|---|---|---|
| LLM 现价=基准×0.9 | `36m, 32.4m` | 保留，快照 `Source=LLM`、`IsAuthoritative=false` |
| 低于 50% | `36m, 17m` | 丢弃→`LlmOutlierDiscarded`，**LLM 调用计数=1**（不重试） |
| 高于 150% | `36m, 56m` | 同上丢弃 |
| 边界=0.5×/1.5× | `36m, 18m` / `36m, 54m` | **保留**（闭区间，边界放行） |
| 无 ITAD 基准 | `null, 9.99m` | 跳过判定、保留（`IsAuthoritative=false`，§6.5） |
| 丢弃后 ITAD 有值 | — | Router 叠加 ITAD 数据，LLM 结果不出现（R3/R4） |

断言点：`HttpClient` 桩计数（丢弃/拒答均**不触发第二次调用**）；快照无 `ModelName` 之外的来源混入；`Money` 负数/3 位币种由 core 守卫（单测顺带验证一次跨域契约）。

## 10. 密钥纪律落地（代码级）

- ITAD key：仅 `IItadKeySource`→`%LOCALAPPDATA%\SWDM\itad.key` 运行时 `File.ReadAllText`+trim；缺失/空→null（=未配置），**不抛**、不写日志、不返回值。仅以 `ITAD-API-Key` 请求头发送。
- LLM ApiKey：内存持有；持久化**只**走 `ICredentialStore`（DPAPI，`credentials.bin`）；config.json 只存 `BaseUrl`/`ModelId`。
- 日志：全部 HTTP 日志经 `RegexRedactionPolicy`（已覆盖 `api_key`/`token`/Bearer/邮箱模式，`Core/Logging`）；Prices 不新增任何明文 key 路径。
- **products 内零预置**：Options 默认全 null；`BaseUrl` 无默认值（无 `http://127.0.0.1:11434` 硬编码）；文档/测试样本一律用占位（`<ITAD_KEY>`/`<BASE_URL>`）。
- 提交前全仓正则扫描（`ghp_/{32,64hex}/api_key/client_secret` 类 + 本域新增模式），扫描脚本随实现批次交付。

## 11. ToS 四约束代码级守护

| ToS | 代码级落地 |
|---|---|
| 须链接/提及 ITAD | `ItadPriceContext.Url`（affiliate 链接**原样透传**给 UI）+ UI 呈现层来源标注（gui 域） |
| 不得暗示官方关联 | 来源标注枚举只有 `Itad`；文案模板"数据来源：isthereanyplay.com（第三方）"由 gui 域定，网络侧不含文案 |
| 不得改数据、但可从自有源扩充 | `PriceSnapshot` 金额字段 ITAD 原值（`amountInt` 直译）；LLM 数据**只叠加不覆盖**（§5 R4）+ 独立 `Source` 标注 |
| 不得成竞品 | 价格模块=单游戏上下文的参考价展示，不做比价/推荐/交易（DEV_PLAN 支柱②边界） |

## 12. 装配契约（sysfeat 域接线，本子域只给配方）

`AppHost.Start()`（`App/Boot/AppHost.cs:91`，sysfeat 域 S0.2 模式）新增：
1. `Prices` 配置节绑定（`BaseUrl`/`ModelId`/超时/country 兜底）——**不含 key**；
2. 复用 `SharedThrottler`/`SharedCircuitBreaker`（**独立 bucket=`itad`**，interval=5s），加子域 `TokenBucketRateGate`；
3. `ItadKeyFileSource`（LOCALAPPDATA 路径常量在子域内，不碰 `PathService`）+ `ICredentialStore`（LLM key）；
4. `IHttpClientFactory`：**ITAD/LLM 客户端不复用 `SteamHttpHeaders` 指纹头**（那是 Steam 端点伪装策略；ITAD 是正规 API key 服务）——sysfeat 需提供裸 HttpClient 出口（若无，经 captain 对账新增，属 sysfeat 域工作项，不属本子域）；
5. 挂 `IPriceChannelRouter` 静态属性供 UI 消费；UI/sysfeat 装配改动一律经 captain 协调（跨域纪律）。

## 13. 未决/待复验清单（评审时一并确认）

【R1】评审裁定落地状态（sn09_review.md §2 六项 accept + §3/§4 四修订+约束）：
- R-A/R-B/R-C/R-D 四条**已在本文档修订**（§4.2 币种回退细则、§7.1 缓存信道+旁路、§8 余量+熔断门面、§3.2 PriceError 删 None+Context 三字段、行引用勘误）→ 实现按修订版进行。
- §2.2 六项决策全部 accept，实现照原设计执行（IsAuthoritative 落地、60 发/5min、裁决序①-④、三空位零预置、缓存分档、无基准跳过离群判定）。

1. **core DTO 差异**：`PriceVerification`/`PriceConfidence` 不存在（§0.2）——确认以 `IsAuthoritative` 落地，或经 captain 要求 core 域 C-x 扩枚举（若 gui 域呈现需要 StalePendingRecheck 强类型，core 扩字段更干净）。
2. 缓存 TTL 三档 + uuid 7 天（全部 §2.4.1 初值，待白天实测频率后调）。
3. `TokenBucketRateGate` 终值（60/5min 起步，随真实使用标定）；熔断 bucket=`itad` 阈值待重标定。
4. LLM 超时 90s / json_object 兼容降级日志策略。
5. SN-6（Retry-After 参数化解析，sn-workshop-dev）交付后替换内部最小解析。
6. 无 ITAD 基准时 LLM 跳过离群判定（§6.5）是否接受。

## 14. baseline 风险

- 新增全部在 `Swdm2.Steam` 项目内新命名空间：不触碰 Downloads/App/Core/UiTests，不改 Web/Workshop/Community/Resilience/News 现有源码（只引用 `ITimeProvider`/`ICircuitBreaker`/`IRedactionPolicy` 类型）→ build 0-0 与 Steam 174/0 回归风险=新文件编译错误/新测试失败，可控。
- 唯一跨域编辑点=sysfeat 装配 +（若选 core 扩字段）core 域，均经 captain。
