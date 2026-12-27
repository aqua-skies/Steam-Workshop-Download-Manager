# SN-7 新闻数据源客户端 · 设计文档（wave A · 仅设计，不写产品代码）

- **任务**：SN-7（wave A）：Swdm2.Steam 命名空间下新增 `News/` 新闻数据源客户端，为 sysfeat S3.2（新闻 VM）提供数据契约。
- **状态**：设计待评审。评审通过前不写任何产品代码（任务书 m00001 明示）。
- **作者**：sn-news-dev（steamnet-lead-v2 下属）。
- **基线**：Steam 测试 174/0、build 0-0，不得回归。本设计不触碰 Resilience/Workshop/Community/Web 现有源码；产品改动限定 `swdm2/src/Swdm2.Steam/News/`，测试限定 `swdm2/tests/Swdm2.Steam.Tests/`。
- **参考**：`swdm2/docs/process/takeover_2.1/steam-net.md` §4/§5/§8；`swdm2/docs/process/takeover_2.1/core.md` C1 段；`StoreSearchWorkshopBrowseSource.cs`（最近端同构模板）。

---

## 1. 核心契约决策（先定契约，後谈结构）

### 1.1 契约签名（定稿建议）

```csharp
namespace Swdm2.Steam.News;

// S3.2 唯一消费入口；形态对齐 IWorkshopBrowseSource
public interface INewsSource
{
    Task<Result<IReadOnlyList<NewsItem>, NewsError>> FetchAsync(NewsQuery query, CancellationToken ct = default);
}

public sealed record NewsQuery
{
    public required AppId AppId { get; init; }        // per-game（强类型，构造守卫 !=0）
    public int Count { get; init; } = 20;             // 期望条数；有效区间 [1,50]
    public string? Language { get; init; }            // ISteamNews "l=" 参数；null=默认 schinese 建议在调用方给
    public string? Feeds { get; init; }               // ISteamNews "feeds=" 过滤；null=不过滤
    public string CacheKey => $"news:list:{AppId.Value}:n{Count}";
}
```

### 1.2 错误类型：**用 `NewsError`，不用 `SteamError`**（评审重点 ①）

任务书 m00001 原文写「`Result<IReadOnlyList<NewsItem>,SteamError>`」，但同任务书「诚实来源标注」条款又写「消费 core C1 的 NewsSource/NewsItem/NewsError，禁复用 SteamError」——**两处直接矛盾**。本设计按以下依据裁决为 `NewsError`：

1. `swdm2/src/Swdm2.Core/Domain/NewsError.cs:5-7` 明文注释：*"错误类型，不复用 SteamError…失败传播一律走 `Result<T,NewsError>`"*（core C1 交付件，同条见 core.md C1 段）。
2. `Result<T,TErr>` 约束 `TErr : struct, enum`——`SteamError` 与 `NewsError` 均满足，形态对齐不受影响。
3. 任务书自身的「先读 Domain 已交付实现再设计」 clause 即为此情形设。

因此 **契约 = `Result<IReadOnlyList<NewsItem>, NewsError>`**；`Result`/`NewsItem`/`NewsError`/`AppId`/`NewsId` 全部消费 core C1 已交付类型，零新建域类型。`SteamError` 仅在内部 ResiliencePipeline seam 处出现（§4.2）。

### 1.3 `Result<T,TErr>` 模式对齐点

- 零默认：成功返 `Ok(list)`，空列表（源确实无新闻）返 `Ok(空)` **或** `Fail(NewsError.Empty)`——见 §1.4。
- 无异常逃逸：所有外部 IO/解析异常映射入 `NewsError`（同 StoreSearch 模式）。

### 1.4 `NewsError.Empty` 语义与降级策略（评审重点 ②）

`NewsError` 注释：*"Empty=空结果（非错误语义，调用方区分）"*。设计决策：

- **Primary 返回 `Ok(empty list)`**（空是合法数据，不是错误）；只有「源载荷解析后 0 条且无法判断是真空还是载荷异常」时才 `Fail(Empty)`（仅 RSS 通道出现，见 §5.2）。
- **`Empty` 不触发降级源重试**：空是源给出的确定性答案，重试只会浪费配额；触发降级的错误集限定 §5.3 矩阵。若评审认为「空也该跨源验证」，改这一条即可，其余结构不变。

---

## 2. 模块结构与文件清单

### 2.1 产品代码（`swdm2/src/Swdm2.Steam/News/`，3 个文件）

| 文件 | 职责 | 行数预算 |
|---|---|---|
| `INewsSource.cs` | 契约（§1.1）+ `NewsQuery` | ~40 |
| `NewsClient.cs` | 唯一实现：主源(ISteamNews)+降级源(store RSS)+缓存+韧性包装 | ~330 |
| `RssFeedParser.cs` | RSS 2.0 → `NewsItem` 解析（`XmlReader` 流式，零正则零新依赖） | ~120 |

**设计取向：单实现类而非「两个 source 类 + 路由器」**。理由：
- `SteamWebApiClient` 即「一个类包裹多个端点 + 私有 Core 方法」的既有范式；两源降级是内部策略，不是两个对外契约。
- 少一层接口/路由器 = 少一层装配复杂度（三原则：精简）；两源各自的独立可测性由 `endpointOverride`（两参独立）+ ScriptedStub 提供，不损失。
- sysfeat S3.2 只需注入一个 `INewsSource`。

### 2.2 测试代码（`swdm2/tests/Swdm2.Steam.Tests/News/`，2 个文件）

| 文件 | 职责 |
|---|---|
| `NewsClientTests.cs` | 离线全套（ScriptedStub 同构，[Trait("Category","News")]，禁 MemberData/ClassData，全 InlineData） |
| `NewsClientOnlineTests.cs` | 白天受控在线（真实 ISteamNews/store RSS，[Trait("Category","Online")]，CI 不跑，跑前请示） |

### 2.3 不新增的东西（显式排除）

- 不新建 `NewsSource`/`NewsItem`/`NewsError`/`NewsId`（core C1 已交付，消费）。
- 不新建 DTO 命名空间；DTO 与解析器留在 `NewsClient.cs` 内部（`internal sealed record`，同 StoreSearch DTO 模式）。
- 不引入 NuGet（RSS 用 BCL `XmlReader`；不用 `System.ServiceModel.Syndication`——它是独立包，违反零新依赖）。
- 不做新闻正文抓取（`Url` 给 UI，正文外部打开；Item 自带 Summary）。

---

## 3. 依赖与装配（零跨域代码改动，一处跨域常量）

### 3.1 跨域依赖（需 sn-workshop-dev / captain 协调，评审重点 ③）

1. **`ThrottleBuckets.News` 常量缺失**：`ThrottleBuckets`（`Steam/Resilience/Throttler.cs`）是 Resilience 域资产，本域禁改。策略：
   - `NewsClient` 内部用 `private const string NewsBucket = "news";`（编译期字面量，零依赖 Resilience 常量）；
   - **建议** Resilience 域补 `ThrottleBuckets.News` + `DefaultIntervals["news"]=50ms`（与现有 api/store 常量同构，消歧义）；两方案等价运行时行为，选哪个由 Resilience 域定。
2. **`Throttler` 默认间隔表无 "news" 桶**：未知 bucket 间隔 = `Zero`（危险！会绕过节流）。**装配契约（写进本设计 + sysfeat S3.2 装配单）**：AppHost 注入 `new Throttler(time, intervals)` 时必须显式给 `{"news", 50}`，不得依赖默认表。这是 50ms 实测标定值生效的唯一路径。
3. **`NewsError` 无 `CircuitOpen` 值**：core C1 缺口。处理见 §4.3。

### 3.2 复用既有组件（零改动）

- `IHttpClientFactory.CreateClient()`（指纹头四件套+ProxyMode）——密钥纪律：本模块零账号零 key，匿名 GET，URL 无任何密钥参数。
- `IAsyncCache.GetOrAddAsync(key, factory, ttl, ct)`（single-flight+不缓存失败+出口深拷贝）。
- `IThrottler`/`ICircuitBreaker`/`ResiliencePipeline.ExecuteAsync`。
- `ITimeProvider`（现为 internal TimeProvider 抽象，`CircuitBreaker` 用；装配从 AppHost）。

### 3.3 装配形态（供 sysfeat S3.2 参照）

```csharp
var throttler = new Throttler(timeProvider, new Dictionary<string, double> { ["news"] = 50, /* +既有桶 */ });
var newsBreaker = new CircuitBreaker(timeProvider, threshold: 3, cooldownMs: 30_000);   // 独立实例
services.AddSingleton<INewsSource>(new NewsClient(httpFactory, cache, throttler, newsBreaker));
```

- 显式注入 breaker（不隐式 new）——SN-13「依赖显式注入收紧」方向一致 + 测试可替换。

---

## 4. 韧性设计（SN-8 同设计覆盖）

### 4.1 双桶双 breaker（关键设计点，依据 steam-net.md §4）

**store RSS 与 storesearch 同 host（store.steampowered.com）= 共享连接熔断风险**。因此**不能把降级源也塞进 "news" 桶**：

| 通道 | host | 桶 | 间隔 | breaker 实例 |
|---|---|---|---|---|
| 主源 ISteamNews | api.steampowered.com | `"news"` | **50ms（§8-B 实测标定值，勿改）** | breaker-news（阈值 3，冷却 30s，候选标定值） |
| 降级源 store RSS | store.steampowered.com | `ThrottleBuckets.Store`（复用既有常量） | 250ms（默认表值） | breaker-store（独立实例，同参数） |

双 breaker 独立实例 = 防跨域计数污染（§5② 同款学费）。Store 桶与 StoreSearchWorkshopBrowseSource **共享 host 但独立 breaker 实例**：bucket 共享是 Throttler 单例内的间隔表（串行化作用），breaker 共享才是污染源——故 breaker 必须各 new 各的。

### 4.2 ResiliencePipeline seam 与错误映射

`ResiliencePipeline.ExecuteAsync<T>(bucket, throttler, breaker, Func<ct, Task<Result<T, SteamError>>>, ct)` 是 `Result<T, SteamError>` 类型化——News 域边界做一次**私有映射**：

```csharp
private static NewsError MapError(SteamError e) => e switch
{
    SteamError.RateLimited        => NewsError.RateLimited,
    SteamError.Blocked            => NewsError.Blocked,
    SteamError.NotFound           => NewsError.NotFound,
    SteamError.Network            => NewsError.Network,
    SteamError.Timeout            => NewsError.Timeout,
    SteamError.Cancelled          => NewsError.Cancelled,
    SteamError.Deserialization    => NewsError.Deserialization,
    SteamError.InvalidConfiguration => NewsError.InvalidConfiguration,
    SteamError.CircuitOpen        => NewsError.RateLimited,   // ⚠ 临时映射，见 §4.3
    _                             => NewsError.Network,        // AuthRequired 等 N/A 分支
};
```

零新机制：不加 wrapper、不改 pipeline；映射是纯函数，全表 InlineData 可测。

### 4.3 `CircuitOpen` 缺口（评审重点 ④，需裁决）

`NewsError`（C1）**无 `CircuitOpen`**，而 pipeline 开态返 `SteamError.CircuitOpen`。三个选项：

- **A（本设计默认，临时）**：映射到 `RateLimited`（语义=「源暂时不可用，稍后重试」，UI 处理路径同）。简单、零跨域改动；代价=UI 无法区分「网络不通」与「主动熔断」。
- **B（推荐终态）**：core C1 补 `NewsError.CircuitOpen` 值（跨域，core 域裁决）。与 `SteamError.CircuitOpen` 的注释立意（UI 区分网络不通 vs 主动熔断）一致。
- C：熔断开态直接降级到次源（不作为错误返回）——**否决**：熔断是保护机制不是路由信号，且会把 store 桶打爆。

裁决请求：评审选 A（临时）还是 B（转 core 域）。选 A 则映射表锁死 + 加单元测试守护；选 B 则本域映射表加一行 + 测试一行。

### 4.4 不做的韧性

- 无重试层（零重试零退避域策略，SN-11 对齐；单发 + 降级 + 熔断已是完整保护）。
- 无自适应节流（Throttler 本无此机制，§10 事实纠正 #2）。
- 无可达门（`IConnectivityGate` 是 community 域模式，api 域 §8-A 实测无门控；网络漂移由 ProxyMode 兜底 + breaker 兜底）。

---

## 5. 双源数据流与降级矩阵

### 5.1 主源：ISteamNews（GET，匿名）

```
GET https://api.steampowered.com/ISteamNews/GetNewsForApp/v2
     ?appid={AppId}&count={Count}&maxlength=300&l={Language}&feeds={Feeds}
```

- 匿名 200；**gid 是稳定主键**（→ `NewsId`，TryParse 守卫）；官方配额 100k/天（§3.3 节流 + 缓存兜底）。
- DTO（internal record，JsonPropertyName 显式）→ `NewsItem` 字段映射：

| DTO 字段 | NewsItem 字段 | 说明 |
|---|---|---|
| `gid` | `Id`（NewsId） | 主键；缺失/空 → 丢弃该条（诚实过滤） |
| `title` | `Title` | 守卫 `!IsNullOrEmpty`，缺失丢弃 |
| `url` | `Url` | 可空 |
| `author` | `Author` | 可空（`feedlabel` 归并来源标注） |
| `contents` | `Summary` | HTML→纯文本剥离（§5.4）+ 截断 maxlength |
| `date` | `PublishedUtc` | unix 秒 → `FromUnixTimeSeconds` |
| `feedlabel` | `FeedLabel` | 诚实来源标注（如「Steam 官方」「开发者公告」） |
| — | `Source` | `NewsSource.SteamNews`（core C1 枚举两值呼应双通道） |
| `tags` | `Tags` | DTO 无 → 空防御拷贝（诚实 null） |

### 5.2 降级源：store RSS（GET，匿名）

```
GET https://store.steampowered.com/feeds/news/app/{AppId}/    → RSS 2.0
```

- 匿名 200 全字段；CDN max-age=120。`RssFeedParser`（`XmlReader` 流式）映射：`item/title→Title`、`link→Url`、`guid→Id`（缺失用 link 作 fallback ID）、`pubDate→PublishedUtc`（RFC822 → `DateTimeOffset.TryParseExact`，失败则 null 诚实标注）、`description→Summary`（HTML 剥离）、`enclosure/@url` 不取（图归 SN-16）。
- RSS 无 author/feedlabel → `Author=null`、`FeedLabel="Steam 商店"`（标注来源=诚实）。
- `<rss><channel>` 缺失或 0 item：**判 `Fail(NewsError.Empty)`**（RSS 结构性空无法区分真空/异常，按钮语义交调用方；主源走 §1.4 规则）。
- XML 异常（XmlException/IOException）→ `Deserialization`。
- **不解析**社区 games RSS（伪 200 错误页）、`/app/{id}/rss/`（302 死链）、社区新闻页（JS 无 SSR）、store appdetails（无 news 字段）——§5.3 矩阵显式禁采纳。

### 5.3 降级矩阵（核心交付之一）

| Primary 结果 | 动作 | 依据 |
|---|---|---|
| `Ok(非空)` | 直接返回（标 `SteamNews`） | — |
| `Ok(空)` | 直接返回（不降级） | §1.4：空是确定性答案 |
| `Fail(Empty)` | 直接返回（不降级） | 同上 |
| `Fail(RateLimited)` | **→ RSS** | 429 类：跨源换 host 有效 |
| `Fail(Blocked)` | **→ RSS** | api 域封禁 |
| `Fail(Timeout)` | **→ RSS** | §8-B 实测：断流是连接级，跨 host 换路径 |
| `Fail(Network)` | **→ RSS** | 同上 |
| `Fail(Deserialization)` | **→ RSS** | api 载荷异常，RSS 独立通道 |
| `Fail(Cancelled)` | 直接返回（**不降级**） | 用户取消，禁止二次 IO |
| `Fail(InvalidConfiguration)` | 直接返回（**不降级**） | query 0 请求 |
| `Fail(NotFound)` | **→ RSS** | appid 无新闻页？store 或有 |
| 次源也失败 | 返回**次源错误** | 最后一次尝试的错误最相关 |
| 次源熔断开 | 次源 Fail(RateLimited 临时映射) 后继续降级流=返回该错 | §4.3 |

**API 侧熔断开态**（breaker-news Open）→ primary 的 pipeline 已返 `CircuitOpen → RateLimited` → 自动降级 RSS（这是唯一 A 选项下"熔断触发降级"的合法路径，仍不共享 breaker）。

### 5.4 HTML→纯文本 Summary（诚实处理）

ISteamNews `contents` / RSS `description` 含 HTML。`NewsItem.Summary` 是 UI 一行预览：
- `<br>`/`</p>` → 空格；剥标签（`<[^>]+>`）；`&amp;` 等 6 个实体解码（`WebUtility.HtmlDecode`，BCL）。
- 截断到摘要长度上限（配置常量 `MaxSummaryChars=200`，超出 `…`）。
- **诚实标注**：剥离失败（异常） → Summary=null，不伪造。不做 markdown 转换（UI 侧 SwdmCard 纯文本呈现，D6）。

---

## 6. 超时设计（body-read 超时 = 本任务硬要求）

### 6.1 三层超时

| 层 | 值 | 实现位置 | 依据 |
|---|---|---|---|
| ① 连接/整体请求 | **15s** | `client.Timeout = _timeout`（同 StoreSearch 默认 15s） | 既有同构 |
| ② **body-read 超时** | **10s**（候选初值） | `var rcts = CTS.CreateLinkedTokenSource(ct); rcts.CancelAfter(_bodyReadTimeout);` 传 token 给 `ReadAsByteArrayAsync(rcts.Token)` | ⚠ **§8 副产品**：实测单发 `ResponseHeadersRead`+`ReadAsByteArrayAsync` **挂起 85 分钟**（代理中途断流；HttpClient.Timeout 不覆盖 body 读取） |
| ③ 降级总时长 | 上限 ≈ 2×15s + 节流 | 主源+次源各走自己的 pipeline | 最坏 ~32s，UI 可接受 |

**②是本设计的关键修复点**：`HttpCompletionOption.ResponseHeadersRead` + ReadAsByteArrayAsync**带 cancellation token**。OCE 捕获 `when(!ct.IsCancellationRequested)` → `NewsError.Timeout`（不是 Cancelled，区分外部取消与读超时）。候选值 10s 依据：载荷小（JSON≈几 KB / RSS<100KB），10s 是 10× 宽裕；终值随真实流量标定后调（SN-8 复测挂勾）。

### 6.2 错误映射（同 StoreSearch 同构）

- `OperationCanceledException`：`ct.IsCancellationRequested` → `Cancelled`；否则 → `Timeout`。
- `HttpRequestException` → `Network`。
- HTTP !2xx：`MapHttpStatus`（429→RateLimited，403→Blocked，404→NotFound，_→Network）。RSS 通道无 429 语义差异（CDN 边缘），复用同表。
- `JsonException`/`XmlException` → `Deserialization`。

---

## 7. 缓存设计（TTL 建议与依据）

### 7.1 缓存载体与键

- 载体：`internal sealed record NewsPage(IReadOnlyList<NewsItem> Items)`（同 `WorkshopBrowsePage` 模式）。
- 键：`NewsQuery.CacheKey`（§1.1，per-appid+count 隔离；Language/Feeds 不入键——同一游戏同列表，语言差异让调用方自管，避免键膨胀；若评审要求入键，改一行）。
- 失败不缓存：`CachedFetchAsync` 内 `result.IsOk==false → throw NewsSourceException(result.Error)`，`?? throw` 还原（同 CommunityPageSource 学费：不污染缓存）。null 结果缓存（负缓存，同 AsyncCache 契约——空列表缓存 10min 是省配额主力）。
- 出口深拷贝由 `AsyncCache` 包揽（JSON 往返），调用方拿到的是副本。

### 7.2 TTL 建议（评审重点 ⑤）

**建议：单一 TTL = 10min（`DefaultNewsListTtl`，类比 CommunityPageSource.DefaultBrowseTtl=10min）**。依据：

1. **类比直接**：同域同作者初值模式（browse 10min）；"detail 30min" 类比不成立——**本模块无详情抓取**（正文在 `Url` 里外部打开），没有 detail 通道就不设 detail TTL，不硬凑。
2. **配额**：100k/天上限；10min/次 = 144 次/appid/天；100 个游戏 = 14.4k/天，7× 余量。
3. **源侧新鲜度**：store RSS 自身 CDN max-age=120s；10min TTL 位于源 TTL 之上（3×），用户可见延迟可接受（新闻非实时性场景）。
4. **降级流配额**：降级放空走 Store 桶（250ms），缓存先于节流命中，进一步降配额。
5. 新条目频率： Steam 新闻发布密度低（每游戏数日一条），10min 粒度用户无感。

（备选 5min/15min：配额 28.8k/9.6k 每天。5min 更"鲜"但 ×2 请求；15min 更省。10min 为中位建议，评审定音。AsyncCache 无假时钟 seam，TTL 过期测试用短 TTL+Task.Delay，同既有缓存测试模式。）

---

## 8. 测试计划（禁 MemberData/ClassData，全 InlineData）

### 8.1 离线 `NewsClientTests.cs`（[Trait("Category","News")]，CI 必跑）

**同构四件套**（ScriptedStub + StubFactory + FakeBreaker + NoOpThrottler，全新复制按本模块改，不动 Workshop 测试文件）：

1. **载荷映射（主源）** [Theory+InlineData 多载荷]：gid/title/author/contents/date/feedlabel → 6 字段对齐；`Source==SteamNews`。
2. **载荷映射（RSS）** [Fact+手写 RSS 字符串]：title/link/guid/pubDate(RFC822)/description → 字段对齐；`Source==StoreRss`；`Author==null`、`FeedLabel=="Steam 商店"`（诚实 null/来源标注）。
3. **诚实过滤** [InlineData 空 gid / 空 title / 坏 unix 时间]：坏条目丢弃，好条目保留；全坏 → Ok(空)。
4. **query 校验** [InlineData Count=0/51]：→ `InvalidConfiguration` + `stub.RequestCount==0`（0 请求断言，同 StoreSearch 模式）。
5. **降级矩阵**（§5.3 每行一个 [Theory+InlineData(错误码)]）：
   - 429/Timeout/Network/Blocked/Deserialization → 2 请求（api 1 + rss 1），结果标 `StoreRss`；
   - Cancelled/InvalidConfiguration/Ok(空)/Fail(Empty) → **1 请求**，无次源调用（RequestCount 断言是关键断言）；
   - 双源失败 → 返次源错误。
6. **桶名+熔断计数**：NoOpThrottler 断言主源 `"news"`、次源 `ThrottleBuckets.Store`；FakeBreaker 断言 1 失败 0 成功（降级路径）与 breaker 独立实例不互染（news breaker 计数 ≠ store breaker 计数）。
7. **body-read 超时**（核心新测）：ScriptedStub delay 写 body（慢 body 载荷），注入 `_bodyReadTimeout=300ms` + body 延迟 800ms → 断言 **`Timeout`** 且测试在 <5s 完成（回归守护 85min 挂起，不真等）。
8. **缓存**：命中深拷贝（改返回 list 不影响缓存再取）；跨 appid 键隔离；失败结果不缓存（连续两次 Fail → 2 请求）；空列表缓存（负缓存 → 1 请求）。
9. **错误映射全表** [InlineData(13 个 SteamError)]：`MapError` 纯函数守护。
10. **可达性**：HTTP 500/502/503 → `MapHttpStatus _→Network`；Content-Type 非 JSON → Deserialization。

### 8.2 在线 `NewsClientOnlineTests.cs`（[Trait("Category","Online")]，白天受控，跑前请示）

- 真实 ISteamNews appid=440 → Ok 且非空且 `Source==SteamNews` 且 gid 全非空。
- 真实 store RSS appid=440 → Ok（或 Empty，按当时页面）。
- 降级链在线：endpointOverride 把主源指向 127.0.0.1:1（连接拒绝）→ 自动降到真实 RSS → Ok。
- **密钥断言**：运行时请求 URL 抓取（StubFactory 包一层记录 RequestUri）→ 断言无任何 key 参数/头（零账号零 key 守护）。
- 本机拓扑：api 直连可用；community 类若需代理——RSS 走 store 域 ProxyMode 自动处理（本机直连可行）。

### 8.3 构建纪律（本任务硬纪律）

串行构建、cmd /c 重定向、TMP/TEMP 工作区化 `%CD%\.dtmp`、每步编辑后 build 0-0 -warnaserror、禁 commit、禁 `--no-build`；CS0246/CS0433 先 rmdir bin/obj；新测试禁 MemberData/ClassData（本计划全 InlineData，已遵守）。

---

## 9. 风险与未决（评审清单）

| # | 项 | 本设计立场 | 需裁决方 |
|---|---|---|---|
| ① | 错误类型 SteamError vs NewsError | **NewsError**（core C1 明文） | 评审/leader 确认任务书笔误 |
| ② | `Empty` 不降级 | 是（空是确定性答案） | 评审 |
| ③ | `ThrottleBuckets.News` 常量归属 | 本域临时字面量 `"news"`；建议 Resilience 域补常量+默认表 | sn-workshop-dev / captain |
| ④ | `NewsError` 缺 `CircuitOpen` | A:临时映射 RateLimited；B:core 补值（推荐） | core 域 / captain |
| ⑤ | TTL 10min 单值 | 中位建议 | 评审 |
| ⑥ | body-read 超时 10s 候选 | 需随真实流量标定 | SN-8 复测挂勾 |
| ⑦ | `maxlength=300` 固定 | Summary 场景够用；正文在外部 | 评审（要参数化改 query 字段） |

**明确排除**：新闻正文抓取、图片下载（SN-16）、社区 RSS 任何变体、正文富文本渲染——全部不在 SN-7 范围。

---

> 本文档为 SN-7 wave A 设计，评审通过后才写产品代码。所有跨域依赖（§3.1 转发 leader→captain）。事实来源：steam-net.md §8-B 标定（50ms 六十发零失败）、§8 副产品（85min body 挂起）、§4（store host 共享熔断）、core C1 交付件（NewsError 禁复用 SteamError）。
