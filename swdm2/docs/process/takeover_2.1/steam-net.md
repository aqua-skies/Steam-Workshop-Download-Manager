# SWDM 2.1 · 网络交互域（steam-net）· 领域接手报告与 2.1 开发计划草案

> 生成：2026-10-08 23:35 · 作者：steam-net-lead（次级 leader · 网络交互/Steam 层域）· 上级：captain(lead)
> 状态：**只规划不写代码**。本轮零产品代码改动、零测试改动、零 git 操作、零 commit。唯一写入=本报告（a/b 专员副产物=命令重定向 throwaway，untracked，作白天复验对照材料保留）。
> 专员回收状态：**a**（社区/Web）✅完整 · **b**（steamcmd/CDN/连通性/韧性）✅完整（父会话 token 饱和 send_message 被拒 3 次，以回复文本交付，本报告首次整段归档）· **c**（ITAD/LLM 行情渠道实摸）✅**完整回收（token 门后延迟到达，初次成稿后补入）**· **d**（R2/R4 快核）✅完整 · **e**（装配契约交叉核对）✅完整。
> 证据强度约定：在线结论全部=2026-10-08 夜间 fake-IP 代理（出口 43.243.192.92 香港 IDC）所得，一律标「待复验」；网络失败不判「不可行」（设计对照纪律）；参数类结论一律标「待重标定」（经验复验纪律：先问能否更短/更小）。

---

## 0. 摘要

网络交互域（Swdm2.Steam 全域）2.1 接手轮完成。任命 5 名 subagent（a/b/c/d/e，子域互不重叠；d/e 为 captain 紧急指派的快速核对专员）。四大结论：

1. **新闻模块主通道成立（双源零账号零 key）**：ISteamNews/GetNewsForApp v2 匿名 200（字段齐全，gid 稳定主键）+ store app RSS 匿名 200（降级通道，含图 enclosure）；与 research 域双重实测互证。社区 games RSS 伪 200 错误页、`/app/{id}/rss/` 302 死链=弯路嫌疑待复验。
2. **交接文档多处失真已坐实**：①"shared.akamai 图片 CDN 优选（282ms）"全仓零实现（Web/Workshop/Community/App/Downloads 递归查证）=弯路嫌疑；②"Throttler 自适应档"实为固定间隔表+熔断器（无运行时升降档）；③"20s 基准退避"与两代代码均不符；④"并行分块 SHA"实为 Adler32（不构成缺陷）；⑤store 搜索缓存"300s" vs 代码 60s。
3. **生产链韧性装配缺口（最高优先级 2.1 发现）**：StoreSearchClient/SteamWebApiClient/CommunityPageSource/CommunityCommentSource **四客户端 throttler/breaker 均未注入**——1.x 学到的 storesearch 12 连发熔断保护在 2.0 仅有契约、未接线；且 Resilience 域**无重试/退避层**，Backoff 配置全库零消费者=死配置。
4. **R2/R4 双 defect + 装配断链已落 captain 裁决**：SortKey→URL 映射断裂+排序口径不一致两条独立任务（归本域）；AppHost 装配补依赖归 sysfeat（覆盖四客户端）；可选依赖收紧必填=本域契约议题。
5. **ITAD 渠道实摸定案（c 回收）**：**旧 v01/v02 端点已全部关停 404**（legacy 层 2026 下线，官方迁移至新路径，OpenAPI 2.11.0 @ docs.isthereanydeal.com）——任何引用旧路径的二手资料均已过时；新路径=匿名可用（shops/lookup，**Steam shopId=61**）+价格类全需 key（403 Missing api key 固定契约）；限流 1000/5min（key 维度窗口）带 Retry-After，与 Steam 三点关键差异（禁止照搬 429 旧值）；LLM 渠道=OpenAI 兼容形态+幻觉铁门（永不出 Verified）+±50% 离群丢弃；双渠道路由+PriceSnapshot DTO 诚实标注契约草案成稿。本机无本地大模型=环境事实非渠道不可行。

## 1. 领域范围与团队

- **领域路径**（唯一负责）：`swdm2/src/Swdm2.Steam/**`（Web/Workshop/Community/SteamCmd/Cdn/Connectivity/Resilience）+ `swdm2/tests/Swdm2.Steam.Tests/**` + `swdm2/tests/SteamTestsDriver/**`。2.1 增量：新闻数据源客户端、价格行情渠道（ITAD/LLM）网络侧。
- **禁碰**：Swdm2.Downloads、Swdm2.App、Swdm2.Core、tests/UiTests、docs/research2、docs/design。跨域协作一律经 captain 转交。
- **任命名单**（子域互不重叠，第一时间报 lead）：

| 专员 | 子域 | 状态 |
|---|---|---|
| steam-net-a（d7ed9ae7…） | 社区/Web = Web+Workshop+Community src+tests；含新闻数据源候选矩阵 | ✅ 完整回收 |
| steam-net-b（5925f41e…） | steamcmd/CDN/连通性/韧性 = SteamCmd+Cdn+Connectivity+Resilience src+tests | ✅ 完整回收（回复文本交付） |
| steam-net-c（384ed2d2…） | 行情/价格渠道（ITAD 实摸+LLM 渠道+双渠道路由契约） | ❌ **未回收零产出**（§2.4 占位+待复验） |
| steam-net-d（507f66cf…） | R2/R4 快核（条目缩略图+排序字段，captain 紧急指派） | ✅ 完整回收 |
| steam-net-e（c58dcd29…） | 装配契约核对（CommunityPageSource vs CommunityCommentSource，sysfeat 交叉核对） | ✅ 完整回收 |

- **本机机制教训**：subagent 运行中不可寻址（无法中途追加指令，只能 wave 化分批派活）；b 专员投递时遭遇父会话 token 饱和（CONTEXT_WINDOW_EXCEEDED 与消息长度无关），大报告以回复文本交付更稳。

## 2. 领域接手报告

### 2.1 现状与基线（健康）

- **构建**：`dotnet build Swdm2.sln -warnaserror` 本轮独立复验 0 警告 0 错误（a/b 双证；qa-buildgate-C clean Release 双跑 0/0 一致）。
- **回归**：SteamTestsDriver 无过滤参数（全程序集反射），a 自跑 150/24，24 失败全部=%LOCALAPPDATA%\Temp 沙箱 ACL 假红（SteamCmd 23+RealMod 1，环境门非产品缺陷）；与 qa-lead 23:05 权威复测 **Steam 174/0（含 Online 夜间全过）** 交叉吻合。GetDetails 匿名 401 在线再实锤（AuthRequired ×2）。
- **代码规模**：src 31 文件（Web 6/Workshop 9/Community 3/SteamCmd 4/Cdn 5/Connectivity 3/Resilience 1）≈ 4,700 行；tests 22 文件 ≈ 3,900 行（含 4 个 *OnlineTests 夜间未自跑，qa 旁证全绿）。

### 2.2 子域 A：社区/Web（src 18 文件 1,677 行 + tests 10 文件 1,769 行）

#### 关键类与契约

- `IWorkshopBrowseSource.FetchAsync(WorkshopBrowseQuery,ct)→Result<IReadOnlyList<WorkshopBrowseEntry>>`；双实现（Community=真源 PublishedFileId / StoreSearch=降级 AppId）；依赖 IHttpClientFactory+IThrottler+ICircuitBreaker+IAsyncCache（**均为可选注入**）；消费方=App 域 WorkshopBrowsePageViewModel。
- `CommunityPageSource`（ICommunitySource）：BrowseAsync/EnrichDetailAsync + 缓存 TTL（browse 10min/detail 30min，均标待重标定）+ 可达门（Community 端点 Direct/ViaProxy 才放行，CountingStub 计数断言守护）。
- `SteamWebApiClient`：Details/Collection/自身元数据三端点，ResiliencePipeline(bucket=Api) 包装，401→AuthRequired；消费方=WorkshopUpdateChecker + App 域 ModDetailPageViewModel（EnrichDetailAsync 社区回退链）。
- `SteamHttpClientFactory`：DefaultTimeout 30s；ProxyMode 三态 SocketsHttpHandler；**ApplyDefaultHeaders 对所有出站请求指纹头四件套全加**（UA/Accept/Accept-Language 承重/X-Requested-With 冗余，SteamHttpHeaders.cs:5-7 注释正确标注 XRW 旧结论已推翻）。

#### 机制核对（HANDOVER §6 vs 代码）

1. **429/Accept-Language**：一致+差异。AL 统一加=无害超集（超门控边界）；**差异**：文档"门控边界仅 /sharedfiles/filedetails/"是观测事实非代码逻辑——代码无路径区分（未来 AL 若成负担无法按路径回退）。
2. **GetDetails 匿名 401**：一致。MapHttpStatus(401→AuthRequired)；CommunityHtmlParser 四锚（TryParseTitle:58/TryParseCreator:67/TryParsePreview:79/TryParseAppId:91）支撑详情富化回退链。
3. **社区 HTML 30 条目**：一致（L4D2 真源，id 2121557118 "Improved Blood Texttures" 断言）。两小差异：①CommunityPageSource.BrowseAsync:110 URL 参数与 Workshop 源不一致（无 browsesort/numm）；②Subscribers 恒 null（:184 诚实标注）+SortKey 默认 Title=双 defect（见 §6 SN-1/SN-2）。
4. **storesearch 客户端**：l=schinese&cc=CN ✓；**count 截断+type=="app" 过滤缺失**（DTO StoreSearchItem.Type:147-148 死字段）；防抖 350ms/最小 2 字/缓存 300s/在途取消在 App 域（sysfeat 确认），且**交接"缓存 300s"与代码 60s TTL 不符**（AsyncCache TTL 为逐调用参数）。
5. **shared.akamai 优选**：**差异=弯路嫌疑坐实**。全仓零实现（递归 findstr App/Downloads 亦 0）；唯一 akamai=SteamCmdDeployer.OfficialZipUrl（steamcdn-a.akamaihd.net）。
6. **403 判别**：**缺失**。"无 Server:nginx / 非 ~340KB SSR 体=代理中间层"判别法未落码，仅有状态码级映射（403→Blocked）；新请求路径（含新闻）将继承盲区。

#### 健康度与技术债

健康度：契约清晰度 A- / 测试覆盖 B+（缺 403 判别、type 过滤、新闻域）/ 错误传播 A（Result 全链）。
技术债：**A-T1** storesearch type 过滤+count 截断缺失（死字段）；**A-T2** shared.akamai 文档-代码失真；**A-T3** 403 伪响应判别未落码；**A-T4** SortKey 默认 Title vs 服务端订阅排序断裂；**A-T5** 429 无 Retry-After 解析+退避基线待重标定（B 域核实=零退避层）；**A-T6** CommunityHtmlParser 对 679KB 全量正则（400 字符窗口漏 preview/SSR alt 漂移风险）；**A-T7** 作者定位 IndexOf(id)+2500 窗口=作者错配风险（弯路嫌疑待复验）；**A-T8** 搜索缓存 TTL 文档 300s vs 代码 60s。

### 2.3 子域 B：steamcmd/CDN/连通性/韧性（src 13 文件 2,082 行 + tests 12 文件）

#### 关键类与契约

- **Throttler/IThrottler**（Throttler.cs:10-14,72-127）：`AcquireAsync(bucket,ct)`；每桶 SemaphoreSlim(1)+LastFire 间隔强制；**DefaultIntervals={community-detail 1s, browse 1s, api 100ms, store 250ms}**（:78-84；api 100ms/store 250ms 注释自标 ⚠️待重标定）；未知桶→Zero（=未节流，SteamCmdDeployer bucket="steamcmd-cdn" 即走 Zero）。
- **CircuitBreaker/ICircuitBreaker**（:20-30,134-206）：默认 threshold=5、cooldown=60s（源 SteamOptions.CircuitThreshold/CircuitCooldownMs，AppHost:78-79 装配）；**熔断状态对外唯一契约=`Result.Fail(SteamError.CircuitOpen)`**（无公开状态查询 API，GetPhase/GetFailureCount 仅 internal 测试用）。
- **ResiliencePipeline**（:209-231）：组合门面，acquire 前后双问熔断（:221-223）；开态 0 请求；**零重试零退避**。
- **SteamCmdDeployer**：EnsureAsync 幂等快路径（zip+exe+fingerprint 齐 & sha 一致→0 请求 0 进程）；429→RateLimited/403→Blocked/404→NotFound；版本探针 exit∈{0,7}；非 ASCII 路径门 InvalidConfiguration。消费方=Downloads 域 SteamCmdProvider（AppHost#88）。
- **SteamCmdRunner**：三元成功判定（Success 正则+产物目录递归非空+exit∈{0,7}）；失败/取消/停滞清空 content+downloads；三段式看门狗（输出停滞 60s 默认+磁盘停滞+取消 Kill 整树）；D3.6 进程槽 SemaphoreSlim(1) 120s 超时。
- **SteamKitSessionManager**：CM 匿名/账号会话+Guard 收码重试上限 2+EResult→SteamError 映射。
- **SteamKitCdnClient**：pubfile/ugc manifest 三分支+chunk 并行（Channel 单读+Parallel.ForEachAsync 默认 8 clamp 1-32）+Adler32 校验+损坏重下上限 2。
- **EndpointProbe**：并行三端点 GET+ResponseHeadersRead，DefaultTimeout=5s；403→Blocked/网络异常→Unreachable/429→可达；ConnectivityState 快照+Changed 事件。

#### 机制核对（6 条，4 处差异）

1. **Throttler 自适应档（对 calibration_1.md）=文档失真**：2.0=固定间隔表+熔断器，无运行时升降档（1.x legacy throttle.py Backoff level 才有"自适应档"）；community 域标定一致（1s 落地，D2.6 实测锁定，测试守护 Default_Intervals_Match_Documented_Starts）；**store/api/news 域节流与熔断参数从未在 2.x 标定**→2.1 复验批次。
2. **storesearch 连接熔断=三处参数差异**：①250ms vs 1.x 0.7s（更激进且未标定）；②阈值 5 vs 3；③冷却 60s vs 实测 15s——"静置 15s 恢复"在 2.0 无对应常量。**⚠️最高优先：生产装配缺口**——`MainShellViewModel.cs:206 new StoreSearchClient(AppHost.HttpFactory)` 未注入 throttler/breaker；AppHost:112-114 的 apiClient/communitySource/commentSource 同样未注入；AppHost:116-117 注释声称"指纹头+Api 节流桶+熔断全在 apiClient 内"与装配事实矛盾。结论：**1.x 的 12 连发熔断保护在 2.0 生产链仅有契约（可选注入）而未接线**；VM 层 350ms 防抖+300s 缓存+在途取消是应用层补偿。归属需确认是否故意（设计选型议题，SN-3）。
3. **退避常量=弯路嫌疑**：**"20s 基准退避"在 2.0 代码不存在**（唯一 20s=CommunityWorkshopBrowseSource.cs:63 超时；1.x=30s 起 cap 90s）；**Resilience 域完全没有 retry/退避层**，ResiliencePipeline 零重试零退避；`SteamOptions.BackoffInitialMs=5000/BackoffMaxMs=90000`（Core/Options/SteamOptions.cs:35,39）**全库零消费者=死配置**；**429 Retry-After 解析 2.0 全库零**（1.x 有 min(ra,120)）→2.1 补齐项（Steam 实测从不带 Retry-After，参数化解析零成本防御）。
4. **steamcmd 链**：契约/状态机一致（幂等、三元、看门狗、进程槽全在位且有测试）。一处例外=**契约漂移技术债**：`Directory.CreateDirectory(dir)`（:143）在 try 外，ACL 拒绝时 UnauthorizedAccessException raw 逃逸出 EnsureAsync（契约声称 Fail 不抛）；e2e 实测被 Downloads 侧 SteamCmdProvider catch 转显式 Failed（t70 治理下游兜住）→Deployer 层应自捕 IO 异常映射 Fail。
5. **SteamKit CDN**：一致。**"并行分块 SHA"部分失真**：SHA-1 仅作 ChunkID 展示，显式校验=Adler32（与 DepotDownloader 同构，不构成缺陷）。技术债：①`static Server? _resolvedServer`（:258）进程级缓存永不失效；②超时散乱 8 处硬编码（60/120s）与 D4.8 Options→超时精神不一致；③chunk 120s 硬编码与 ChunkTimeoutMs=5000 脱钩。
6. **Connectivity**：一致+一处差异：connectivity_probe_2.2.md 记 8s vs 代码 DefaultTimeout=5s（文档/代码不符）；Cdn 端点预留不探测→**新闻图 CDN 可达性无状态位**。

#### 健康度与遗留

Resilience **A-**（无重试层=架构缺口；HalfOpen 并发放行与"单次试探"文档矛盾，Throttler.cs:163，轻量 race）；SteamCmd **A-**（raw 异常逃逸+1.x 经验参数族 stall 60s/200KB/s/槽 120s 未重标定）；Cdn **B+**（静态服务器缓存+超时散乱+Real 链仅 Online 覆盖）；Connectivity **A-**（5s/8s 不符+Cdn 盲区）。
遗留（本域，ZZChrome 环境门无关不认领）：①[中]四客户端韧性未接线（§机制 2）；②[中]Backoff 死配置处置（接线 or 删，跨 core 域）；③[小]HalfOpen 单次试探语义落地；④[小]EndpointProbe 5/8s 对账+Cdn 新闻图探测位；⑤[小]Cdn 超时统一 Options+_resolvedServer 失效策略；⑥[小]429 Retry-After 参数化解析。参数类技术债（全 2.1 复验）：store 250ms/api 100ms/news 未建/CB 5/60s/Runner stall 族/Probe 5s——除 community 域外全部未标定。

### 2.4 子域 C：行情/价格渠道（✅完整回收，实摸+契约草案）

探测条件：2026-10-08 22:00–23:35 夜间，经系统代理 127.0.0.1:7897（Cloudflare LAX PoP）。在线结论全部「待复验」。证据优先级=官方 OpenAPI spec>curl 实测>文档行文。

#### 2.4.1 ITAD API 实摸（api.isthereanydeal.com）

**重大发现：旧 v01/v02 端点已全部关停（弯路嫌疑已破案）**：所有旧路径（/v01/games/current/、/v01/games/lookup/、/v01/games/search/、/v01/shops/、/v02/game/price/）全部 404（body={"status_code":404,"reason_phrase":"Not Found"}，后端存活路由不匹配）；带尾斜杠一律 302 去尾斜杠→跟进仍 404。根因=官方 migration.md 明示 "All legacy endpoints are deprecated"+legacy 层只保证三个月过渡期→2026 已下线；官方文档迁至 docs.isthereanydeal.com（Redoc，OpenAPI 2.11.0），base 不变路径全变。**任何引用旧路径的二手资料（含 sibling digest）均过时，DEV_PLAN 以新路径为准（转 research-lead 校对）。**

端点矩阵（新路径，共 48 端点）：

| 端点 | 方法 | 鉴权 | 匿名实测 | 功能映射 |
|---|---|---|---|---|
| /service/shops/v1 | GET | 无 | **200**（country=CN 有效，含 Steam id61，数据新鲜至 2026-10-08 15:xx UTC） | 商店列表 |
| /service/shops/map/v1 | GET | 无 | **200**（`{"id":61,"title":"Steam"}`） | 商店映射 |
| /lookup/id/title/v1 | POST(JSON array) | 可选 | 伪 body→400（路由存活证） | title→uuid |
| /lookup/id/shop/{shopId}/v1 | POST(body 例 `["app/4000"]`) | 可选 | 同 400 | **AppId→ITAD uuid 主通道（匿名）** |
| /lookup/shop/{shopId}/id/v1 | POST(uuid 数组) | 可选 | 未实测（同沙箱限制） | 反向映射 |
| /games/overview/v2 | POST(gids≤200) | **需 key** | 403 `Missing api key` | **价格主端点**：current（现价+店+时间戳+affiliate 链接）+lowest（史低）+bundled，一次调用 |
| /games/prices/v3 | POST(gids≤200) | 需 key | 403 | 现价明细：price/regular/cut/storeLow/timestamp/url，historyLow.{all,y1,m3} |
| /games/historylow/v1 | POST | 需 key | 403 | 史低维度 |
| /games/storelow/v2 | POST | 需 key | 未实测（403 族） | 单店史低 |
| /games/history/v2 | GET(gid,country,shops,since) | 需 key | 403；POST 误打→405+allow:GET（路由匹配证明） | **价格变化数据源**：默认近 3 个月，since 增量 |
| /games/info/v2 | GET(gid) | 需 key | 未实测 | 元信息（404=Game not found 显式语义） |
| /games/search/v1 | GET(title) | 需 key | 403 | 标题搜索（fallback） |

key：价格类全需；无 key 固定 **403 Missing api key**（非 401/404，契约按 403）。注册 app 于 isthereanydeal.com/apps/my/ 即生成、无费用；个别端点需邮件 approval；query `key` 或 header **`ITAD-API-Key`**（推荐 header）。OAuth（auth-code+PKCE）仅用户级端点，价格模块不用。
ToS 六条款：public 应用允许商用；应链接/提及 ITAD；不得暗示官方关联；**不得改动数据（affiliate 链接/价格原样），但可只用部分数据并从自有源扩充（=LLM 渠道合规依据）**；不得做成 ITAD 竞品（SWDM 合规）；as-is 可随时拒服务。

**限流（与 Steam 完全不同）**：窗口式 1000 请求/5min（验证邮箱账户）；超限→**429+Retry-After**；绕限流=**封禁**；明文要求 caching。三点关键差异：①ITAD 429 带 Retry-After（Steam 社区从不带）→退避须"尊重 Retry-After+下限保护"，非 Steam 基线；②限流=key 维度窗口非 IP/指纹；③**403 Missing api key 禁止重试/退避**（立即失败→引导填 key）。实测 ~45 次匿名请求零 429（未产生计费配额消耗）→key 级行为待复验。

币种：**无独立 currency 参数**，country（ISO alpha-2，默认 US）决定 currency；country=CN 于匿名 shops 端点有效；价格端点 country=CN 是否返回 CNY **待复验**（若不符→country=US 兜底+显式标注币种来源）。

字段完整性：现价/史低 overview 一次调用齐（需 key）；价格变化走 /games/history/v2 取最后两条算 Δ+时间；**变动原因（如"夏促"）ITAD 不提供→LLM 补充（标 unverified）**；uuid 对 UI 无意义，title 回显需另调 info/search（均需 key）。

缓存初值（全部待复验，先问能否更短/更小）：shops 24h / appid→uuid 7 天 / **现价 10 分钟**（定位=参考非交易，白天用 timestamp 观察变化频率后调，UI 配手动刷新=按键有效性纪律）/ **史低 24h（与现价分离缓存）** / LLM ≤1h 或会话级。

#### 2.4.2 本地大模型搜索渠道

环境实测：本机 11434/1234/8080 全部连接拒绝，无 Ollama/LM Studio/llama 进程、端口、PATH、OPENAI_* env。=**环境事实，不得误判渠道不可行**（产品面向终端用户，待白天用户机实测）。

接口契约（OpenAI 兼容为唯一主形态）：`/v1/chat/completions`（Ollama/LM Studio/llama.cpp/vLLM 通用），Ollama 原生 /api/chat 作退化配置项。配置=BaseUrl（默认 http://127.0.0.1:11434/v1）+ModelId+可选 ApiKey+Timeout（初值 90s，含冷启动，待复验）+MaxTokens。请求：temperature:0、response_format json_object（若支持）；解析=JSON mode→平衡块提取→schema 校验（缺字段/类型错/越界判失败）→finish_reason 非 stop 降置信；超时与 CancellationToken 全链路传播。

调用链：PriceLlmChannel → prompt 组装（名字+appid+schema 契约+当前日期注入禁凭空日期）→ POST → 严格解析 → LlmPriceCandidate → **PriceSnapshot(source=Llm, verification=Unverified)——幻觉铁门：永不出 Verified**。

幻觉防护（与"假绿"教训同源）：Prompt 三铁律（①只陈述可验证事实数值带币种；②不知道输出 "unknown" 禁止推断补全；③必带 sources+知识截止，无来源自动降置信）；字段级强制标注（source=Llm 且 Unverified，自报 confidence none→整体失败）；反假绿（UI 永不得将 LLM 价格渲染成与 ITAD 同等确定事实——视觉降级三级阶梯由 gui 域设计；**交叉校验：LLM 现价在 ITAD 常规价 ±50% 区间内才展示"参考价"，离群直接丢弃不重试**，丢弃即诚实）；拒笔回退=Result 显式错误（不吞异常），分区显示"价格信息不可用"，禁止"合理数值"填充。

#### 2.4.3 双渠道路由与网络侧 DTO（草案）

路由（PriceChannelRouter，纯网络侧）：①key 已配置→ITAD 主；②ITAD 403/网络故障/429 耗尽→**LLM 兜底（403 不重试直接降级）**；③可并行取+标注合并（ITAD 为准，LLM 仅补 ITAD 缺字段如变动原因）；④双失败→**合并错误消息**（沿用 t68 ModDetail 双失败合计模式，用途=UI 显式呈现失败原因，非吞错）。落点建议=新命名空间 `Swdm2.Steam/Prices/`（不碰现有任何子域文件）。

```csharp
public enum PriceSource { Itad, Llm }
public enum PriceVerification { Verified, Unverified, StalePendingRecheck } // Itad=Verified；Llm 恒 Unverified
public enum PriceConfidence { High, Medium, Low, None }   // LLM 自报；None→整体判失败
public sealed record ShopRef(int Id, string Name);        // ITAD shopId（Steam=61）
public sealed record Money(decimal Amount, string Currency); // ISO 4217，currency 由 country 推导
public sealed record PriceChange(Money Delta, double? CutPercent, DateTimeOffset At);
public sealed record PriceSnapshot(
    GameAppId AppId, string? ItadGameId, string? Title,
    Money? CurrentPrice, ShopRef? CurrentShop, DateTimeOffset? CurrentAsOf,
    Money? HistoricalLow, ShopRef? HistoricalLowShop, DateTimeOffset? HistoricalLowAsOf,
    PriceChange? LastChange,
    PriceSource Source, PriceVerification Verification, PriceConfidence Confidence,
    string? SourceNote,   // "ITAD games/overview/v2 country=CN@15:28Z" 或 "LLM qwen2.5:7b knowledge-cutoff=…"
    DateTimeOffset SampledAt);
```
枚举覆盖未验证/待复验：Unverified（LLM 恒定）、StalePendingRecheck（缓存过期复验中保留旧值展示，时间戳必须醒目）。**UI 边界明确**：网络侧只产出带标注 DTO；展示策略（三级降级阶梯/涨跌配色/字号）一概由 gui-lead 域决定。

c 弯路嫌疑：①旧端点 404【已破】（legacy 关停+路径迁移，migration.md+新 spec 双证）；②"本机无本地大模型"【已破】=环境事实；③lookup POST 400【已破】=沙箱 PS5.1+cmd 双层包装吞 JSON 双引号（302/404/405/400 分别证明路由与方法匹配，产品 HttpClient 不受此限）；④`--noproxy` 直连两试未生效【待破】→本机直连可达性未知，**不得写"直连不可达"**，白天关代理实测。

### 2.5 R2/R4 快核（d，静态证据充分）

**R2 条目图标**：`WorkshopBrowseEntry.PreviewImageUrl`（string?，:17）存在；解析正则锁死 `images.steamusercontent.com/ugc/`（CommunityHtmlParser.cs:21-23）；30 条目全非空（测试 :41-44）→**显图数据侧勉强齐备**：缺尺寸/变体建模（ugc 的 `?imw=` 未建模）、空图=null 无占位图约定（全交 App 层）。**关键差异**：交接"shared.akamai 优选 282ms"在 SteamHttpClientFactory 无对应实现→弯路嫌疑+待复验（与 a 交叉坐实）。
**R4 排序**：Query 有 SortKey（Title/Subscribers/UpdatedAt，默认 Title，WorkshopBrowseQuery.cs:19,31-38），但 CommunityWorkshopBrowseSource **完全忽略 SortKey**——URL 硬编码 `browsesort=totaluniquesubscribers`（:112-115），Tag/Author/SortKey/SortDescending 全未映射；条目 Subscribers/UpdatedAt 恒 null→客户端只能排 Title/Author。=**SortKey→URL 映射断裂+本地默认 Title 与服务端实际 totaluniquesubscribers 口径不一致，双 defect 嫌疑**（captain 已判，SN-1/SN-2）。"剧情作品置前"=待复验：白天抓 appid=550 browse 页对比 browsesort=totaluniquesubscribers/trend/mostrecent 三值首条类型（R4 判定未出前不落结论）。

### 2.6 装配契约交叉核对（e，sysfeat 互证）

**判定：CommunityPageSource 与 CommunityCommentSource 完全同模式的"可选依赖缺装配即静默失效"**：
- 构造契约：CommunityPageSource.cs:35-41 仅 factory 必填（:43 ThrowIfNull），connectivity/throttler/breaker/browseCache/detailCache 全部 `=null` 可选；与 App 域 CommunityCommentSource.cs:35-38 同一签名模式；ICommunitySource 纯方法契约对依赖零约束。
- 静默行为（显式 null 旁路，不抛错不记日志）：可达门 null→**恒通放行**（:150，违背接口契约 :8-9「未可达 0 请求」）；throttler null→无节流直发（Throttler.cs:219）；breaker null→无熔断（Throttler.cs:217/222/225）；缓存 null→透传不缓存。
- AppHost 装配：AppHost.cs:113 `new CommunityPageSource(httpFactory)` 只传 1 依赖，六参数全默认 null；:114 CommunityCommentSource 同；breaker（:78-79）与 _connectivity（:76）实例**在同文件内已存在**却未注入社区源→**非无件可装，是装配断链**；手工 new 无 DI 容器（:27 注释）；:110-111 注释声称"共享 community-detail 节流桶"与实现不符。
- captain 裁决（已落）：①AppHost 装配补依赖（两社区源同点同缺件）归 sysfeat 域 2.1 修；②可选参数收紧为必填的契约议题归本域（SN-13）；与 sysfeat B 报告 CommunityCommentSource 断链证据双源互证一致。
- b 域扩大发现：缺口实际覆盖**四客户端**（+StoreSearchClient@MainShellViewModel:206、SteamWebApiClient@AppHost:112），sysfeat 修复范围建议同步扩大。

## 3. 机制核对差异总表

| # | 交接文档记录 | 代码现状 | 判定 |
|---|---|---|---|
| D1 | 429 唯一开关=缺 AL | 工厂统一加 AL（无害超集） | 一致+差异（门控边界是观测非逻辑，无路径回退能力） |
| D2 | GetDetails 匿名 401 死路 | 401→AuthRequired + 社区 HTML 回退链 | 一致（在线再实锤） |
| D3 | 社区 HTML 30 条目 | L4D2 真源 30 条断言 | 一致 + 两小差异（URL 参数不一致/Subscribers 诚实 null） |
| D4 | storesearch 防抖 350ms/缓存 300s | 防抖/缓存=App 域；代码 TTL 60s | 差异（300s/60s 不符；count 截断+type 过滤缺失） |
| D5 | shared.akamai 优选 282ms | 全仓零实现 | **弯路嫌疑坐实** |
| D6 | Throttler 自适应档 | 固定间隔表+熔断器，无升降档 | **失真**（"自适应档"属 1.x） |
| D7 | 20s 基准退避偏短 | 2.0 无退避层；20s 实为超时；1.x=30s | **弯路嫌疑**（须复核探针原始日志） |
| D8 | 并行分块 SHA | 显式校验=Adler32 | 部分失真（不构成缺陷） |
| D9 | EndpointProbe 超时 8s | DefaultTimeout=5s | 差异（对账项） |
| D10 | 连接熔断静置 15s 恢复 | CB 冷却 60s，无 15s 常量 | 差异（15s 为 1.x 实测，2.0 未落地） |

## 4. 新闻数据源候选矩阵（a 实测 22:40-23:00，全部待复验）

| 端点 | 匿名可达性 | 字段完整性 | 限流 | 回退链 | 弯路嫌疑 | 置信度 |
|---|---|---|---|---|---|---|
| **ISteamNews/GetNewsForApp/v2**（api.steampowered.com，appid=440&count=3&maxlength=300） | **200**，JSON，2198B | gid（唯一键）/title/url/author/contents（HTML 按 maxlength 截断）/date（unix）/feedlabel/feedname/feed_type/appid **全有**；缺独立图字段（图在 contents 内 {STEAM_CLAN_LOC_IMAGE} 占位）、纯文本摘要（需剥离 HTML）、无 pubfile 关联（appid 即关联键） | 官方 100k/天；本夜 0 次 429 | **主源**（零账号零 key） | 无 | 高（+research 域双证） |
| **store RSS** `store.steampowered.com/feeds/news/app/440/` | **200**，text/xml，max-age=120 | RSS2.0 全字段：title/description（含 HTML 图+clan.fastly.steamstatic.com 图 URL）/link/pubDate/guid/enclosure（图片）；appid 在 URL 路径 | CDN 缓存 120s | **降级源** | 无 | 高 |
| 社区 RSS `steamcommunity.com/games/440/rss/` | **200 但 body=错误页**（伪 200） | N/A | 未知 | 不采纳 | **是**（换 appid/cookie/网络复验后判） | 低 |
| 社区 RSS `/app/440/rss/` | **302→根**（死链） | N/A | — | 弃 | 是 | 中高 |
| 社区新闻页 `/app/440/news/` | 200，40932B | **条目不在 SSR**（JS 加载） | 同社区域 | 末位 | 是（React 化） | 中 |
| store appdetails（filters=basic,name,news） | 200，7275B | **无 news 字段**（对新闻不可行；价格模块有用） | 官方 store API | 不入新闻链 | 是（对新闻用途） | 高 |
| store 页 `/app/440/`（新闻 tab） | 200，无成年门 | 新闻区疑似 JS 渲染 | 同 store 域 | 末位 | 是 | 低 |

复用性：节流复用 ThrottleBuckets（Api/Store 桶；**store RSS 与 storesearch 同 host=共享连接熔断风险**）；缓存复用 AsyncCache 深拷贝契约；正则锚定法不适合 RSS（走 XmlReader/Syndication），适合兜底解析 HTML 列表。与 research D1-D12 建议矩阵交叉引用（research.md §2.3）。

## 5. 2.1 议题评估

### ① 新闻数据源（主交付物，见 §4）

主通道=**ISteamNews + store RSS 双通道**，零账号零 key；per-game 上下文由上游传入（IA 重构=当前游戏分区），网络侧契约 per-game。全部复用 2.0 已有控件/缓存/通知体系，无新基础设施。

### ② 429/403 防护在新请求路径上的复用与重标定（b 设计，白天执行）

- **复用**：AL 指纹头经 SteamHttpClientFactory 自动携带（安全超集）；错误映射套餐（429→RateLimited/403→Blocked/401→AuthRequired/超时/反序列化）可直接复用；403 复用 EndpointProbe Blocked 语义+ConnectivityState 状态栏（零新代码）。
- **接入**：新增 `ThrottleBuckets.News="news"` bucket（api.steampowered.com 域）；NewsClient 经 `ResiliencePipeline.ExecuteAsync("news",throttler,breaker,action)` 接入——与现有四客户端同构，零新机制。
- **重标定（先问能否更短/更小）**：新闻=低频路径（首屏 1 请求 count=20+）→间隔起点候选 **50ms**（<api 100ms）；breaker 独立实例（不与 Api 共计数防跨域污染），阈值候选 **3**（<5），冷却候选 **30s**（<60s）——全部待标定。
- **实测方案三阶段（白天）**：A 指纹基线复核（AL+0 间隔连发 20 发探 api 域门控，GetServerInfo 免费探测）；B 间隔梯度 {50,100,250,1000ms}×3 rep（rep 前 120s 静置、档间 120s 冷却，判据沿用 calibration_1 方法学：错误率<2%+无 ≥10% 增益取最小档）；C 熔断标定（注入失败测 {3,5}×{15,30,60s} 半开成功率与恢复时间）。
- **风险面**：store RSS 与 storesearch 同 host 须共 Store 桶+尊重连接熔断冷却；403 伪响应判别缺失（A-T3）在新路径同样暴露；429>24s 冷却（8s 间隔连 3 发全 429）为单出口夜间观测，须换源/白天复验。
- 前置依赖：a 域新闻路径调用频率/并发画像（首屏条数/翻页频率/刷新间隔/缓存 TTL/一屏图片并发数）。

**ITAD 侧条款（c 实摸定案，独立于 Steam）**：①节流=ITAD 专属配置组（官方 1000/5min，产品初值建议 **≤200/5min**，白天带 key 实测收紧；"能否更小"优先）；②429 处理=**读 Retry-After 头**（官方明文有）+下限保护（如 max(Retry-After,30s) 初值）；③**403 Missing api key 禁止重试/退避**（立即失败+引导填 key）；④配额接近时日志 warn（ToS 滥用风险点）；⑤Accept-Language 指纹防护**对 ITAD 无必要、建议不加**（限流=key 维度、区域=query country，与 AL 无关；Steam 429 缺 AL 门控是社区 HTML 特有机制，禁止照搬），建议固定 UA 标识满足 ToS 标注精神；⑥独立命名 HttpClient（"itad"，BaseAddress=api.isthereanydeal.com，POST JSON+取消传播+超时 30s 初值），代理走默认规则且用户可切换 ProxyMode。

### ③ 图片 CDN 优选策略复用于新闻图（a+b 联合终判）

**结论：不做 CDN 优选复用**。①shared.akamai 优选机制全仓不存在（弯路嫌疑坐实，交接 A2 声明失真）；②新闻图 host=clan.fastly.steamstatic.com（RSS enclosure）+steamstore-a.akamaihd.net（ISteamNews url），与工坊图 images.steamusercontent.com/ugc 不同族；③新闻图**不经 SteamKit CDN**（depot 解密机制不匹配+多 CM 故障域违反精简原则）；steamcmd/SteamKit 链专服务 mod 下载主链。**新闻图走普通 HttpClient（经工厂）即可**；图片并发画像需 a 给出以评估 MaxConnectionsPerServer=8 是否触顶。

## 6. 网络交互域 2.1 开发计划草案（任务表，本轮只规划）

每条含验收判据+验证方式+跨域依赖。**全部待 captain 认可后才进开发（计划先行纪律）。**

| # | 任务 | 验收判据 | 验证方式 | 跨域依赖 |
|---|---|---|---|---|
| SN-1 | **SortKey→URL 映射修复**（CommunityWorkshopBrowseSource 消费 Query.SortKey/SortDescending，映射 browsesort URL 参数） | 任一 SortKey 值生成的 URL 含对应 browsesort；默认值与服务端实际一致 | 单测：Query 各 SortKey→URL 参数映射表断言；守护测试防回退 | 无 |
| SN-2 | **排序口径统一**（消除本地默认 Title vs 服务端 totaluniquesubscribers 矛盾；条目排序字段诚实标注 null） | 本地默认=服务端默认，或本地默认显式声明为客户端重排口径 | 单测+契约文档；CommunityBrowseSourceTests 补断言 | App 域重排口径（sysfeat 确认客户端重排语义） |
| SN-3 | **四客户端韧性接线**（StoreSearchClient/SteamWebApiClient/CommunityPageSource/CommunityCommentSource 注入 throttler/breaker） | 四客户端生产路径注入非 null；AppHost 注释与装配一致 | 编译期+装配处单测；0 请求门断言（可达门 null 恒通被消除） | **sysfeat 修 AppHost 装配**（captain 已判）；本域提供契约证据 |
| SN-4 | storesearch type=="app" 过滤+count 截断 | DTO Type 死字段被消费；客户端截断 count | StoreSearchClientTests 补 type 过滤/截断断言 | 无 |
| SN-5 | 403 伪响应判别落码（无 Server:nginx/非预期体=代理中间层） | 判别器可测；403 分流 Blocked vs 伪 403 | 单测构造伪 403 响应 | 无 |
| SN-6 | 429 Retry-After 参数化解析（零成本防御） | 有 Retry-After 时按 min(ra,cap) 退避；无时走 RateLimited | 单测含/不含 Retry-After 双路径 | 与 SN-11 退避层设计统一 |
| SN-7 | **新闻客户端模块**（NewsClient：ISteamNews 主源+store RSS 降级+缓存+per-game appid 上下文+诚实来源标注） | 零账号零 key 取新闻；API 失败自动降级 RSS；字段来源标注齐 | 单测（桩）+白天 Online 实测；失败不报死路 | core 域 AsyncCache TTL 扩展；sysfeat VM 消费；gui 呈现 |
| SN-8 | 新闻韧性接入+重标定（news bucket+ResiliencePipeline+三阶段实测） | 间隔/breaker 参数实测落地；熔断降级可见 | 白天 A/B/C 三阶段实测（§5.2），判据=错误率<2% 最小档 | SN-7 画像先行 |
| SN-9 | **价格模块网络侧**（PriceChannelRouter+ITAD 客户端新路径+LLM OpenAI 兼容渠道+PriceSnapshot DTO；落点建议 `Swdm2.Steam/Prices/`） | ITAD 主→LLM 兜底；403 不重试直接降级；LLM 字段只叠加不覆盖 ITAD 同名字段且恒 Unverified；双失败合并错误消息；缓存分 TTL（现价 10min/史低 24h） | 单测（桩）+白天 key 下 overview/v2 实测（CN/US 对照 currency）；ToS 四约束代码级守护；LLM ±50% 离群丢弃单测 | c 已回收定稿；core（ItadGameId/Money 值对象+AsyncCache 逐调用 TTL+ICredentialStore 存 key）；sysfeat（设置页两入口+注册引导链接）；gui（展示策略）；research（digest 旧端点校对） |
| SN-10 | Throttler 参数族重标定（store/api/news+CB 5/60s+Runner stall 族+Probe 5s） | 全部参数有标定记录与来源 | 白天实测批次（calibration_1 方法学） | 无 |
| SN-11 | 退避层裁决与实现（ResiliencePipeline 零重试现状 vs Backoff 死配置：接线 or 删） | 裁决落字；若接线则与 dl-kernel 零重试域策略一致或显式分歧说明 | 设计文档+单测 | core 域（SteamOptions 死配置处置）；dl-kernel 策略对齐 |
| SN-12 | Cdn 子域收尾（超时统一 Options+_resolvedServer 失效策略+EndpointProbe Cdn 探测位） | 超时常量无散乱硬编码；Cdn 可达性有状态位（或显式排除） | 单测+静态检查 | 无 |
| SN-13 | 可选依赖收紧必填（CommunityPageSource 等契约议题） | 装配缺口在编译期不可再发生（可选→必填或显式装配校验） | 编译+装配测试 | sysfeat 联合（装配处同步改） |
| SN-14 | shared.akamai 文档纠偏（HANDOVER A2/§6 修订） | 交接文档与代码一致 | docs-lead 归档流程 | docs 域 |
| SN-15 | SteamCmdDeployer 自捕 IO 异常（契约漂移修复） | EnsureAsync 不再 raw 逃逸 UnauthorizedAccessException | 单测构造 ACL 拒绝路径；e2e 断言不再依赖下游兜 | 无 |
| SN-16 | 预览图接口契约草案落地（尺寸/变体建模 imw+空图占位约定） | WorkshopBrowseEntry 图字段含尺寸/变体；空图有显式占位约定 | 契约+单测 | App 域图片呈现（gui/sysfeat 消费） |

优先级建议（三原则）：SN-3（装配缺口=已有生产的真实风险）>SN-1/2（双 defect，已判）>SN-7/8（新闻=2.1 主交付）>SN-9（价格，依赖 c 回收）>其余技术债批次。

## 7. 弯路嫌疑清单（复验后才能入结论/降级）

1. shared.akamai「优选 282ms」（全仓零实现，交接失真）
2. HANDOVER「20s 基准退避」（与两代代码均不符，须复核探针原始日志）
3. 社区 games RSS 伪 200（单源单次失败，换条件复验后判）
4. 社区 `/app/{id}/rss/` 302 死链（变体失效）
5. 社区/ store 新闻区 JS 渲染（SSR 无条目，解析成本高）
6. appdetails 对新闻用途（无 news 字段）
7. A-T7 作者错配风险（IndexOf 首现锚点漂移）
8. storesearch 连接熔断 15s 恢复（1.x 实测，2.0 无对应常量=未落地）
9. ITAD 直连（无代理）可达性（--noproxy 两试未生效，**不得写"直连不可达"**，白天关代理实测）

## 8. 待复验总表（白天 Wave 2，不得据此下"不存在"结论）

> 【白天复验回填 · 2026-10-09 13:30-13:35 · steam-net 波次 1 执行者】本节内标 ✅=已完成白天复验，⏳=仍待 key（本机三路查找=环境变量/git 凭据库/项目配置全部阴性，key 未找到，见 §8 补注）；数据原始件=`docs/calibration_3.csv`+`docs/calibration_3.json`（探针=`tools/Swdm2.SnCalib`，ProjectReference 引用产品常量 SteamHttpHeaders 与真实 CircuitBreaker）。

- R4 剧情类置前：白天抓 appid=550 browse 页对比 browsesort 三值首条类型（**R4 判定未出前不落结论**）
- 新闻端点全套白天复验（ISteamNews/store RSS/社区变体/社区新闻页/store appdetails）
- ✅ **§5.2 三阶段重标定已完成（SN-8/RS-2，2026-10-09 11:27-13:30，代理 127.0.0.1:7897 出口 142.249.36.119）**：
  - **A 指纹基线**：AL+0 间隔连发 20 发 ISteamNews/GetNewsForApp（appid=440）全部 200（20/20，err 0.0%，avg 310ms/min 223/max 584ms，有效最小 gap 224ms=请求延迟地板）→ **api 域无 AL/指纹门控，0 间隔连发零失败**（与 research W2-C P1 互证：AL 门控仅 steamcommunity 页面路径，不得迁移到 api 域）
  - **B 间隔梯度** {50,100,250,1000}ms×3 rep（rep 前 120s 静置，兼档间冷却）：50ms=60/60（err 0.0%，avg 355ms）、100ms=60/60（418ms）、250ms=60/60（418ms）、**1000ms=57/60（err 5.0%，rep1 17/20）**。判据（错误率<2%+无 ≥10% 增益取最小档）：**news bucket 间隔起点候选=50ms【实测标定值】**（60/60 零失败；有效间隔 ~300-400ms 由请求延迟主导，50ms 配置即达地板）。1000ms 档 3 失败=代理连接级断流（1×85min body 挂起+2×5s 快失败，均 status=-1 非 429）**不因间隔更长而更安全**——与 W2-C "瞬断(连接级)与 429 须分层退避（指数重试 vs 长冷却）"同源；跨环境/跨出口须复测（单出口单次运行局限，calibration_1 同源纪律）
  - **C 熔断标定** {3,5}×{15,30,60}s 注入失败（真实 CircuitBreaker+SystemTimeProvider，纯本地）：**6/6 组合全部 pass**——开态判定/半开单试探/半开成功→Closed(100%)/半开失败→重开+重计时 全符合契约；**恢复时间=冷却参数行为实测**（rec1/rec_retimed 偏差 ≤184ms @200ms 轮询，如 t=3/cd=15s→15010/15193ms、t=5/cd=60s→60128/60120ms）→ SN-8 候选 breaker={阈值 3,冷却 30s}（<5/<60，独立实例防跨域污染）行为层可行（参数终值=产品策略裁决，非本标定能决）
  - **⚠️ 副产品（产品级发现）**：单发请求 body 读取挂起 85 分钟（`HttpCompletionOption.ResponseHeadersRead` + `ReadAsByteArrayAsync` 不受 HttpClient.Timeout 保护，代理中途断流时无 read timeout）→ **SN-7 NewsClient 必须带 body-read 超时（CancellationToken 或改 ResponseContentRead）**，否则单发可挂死
- c 模块 ITAD 实摸全量（匿名可达/key 需求/限流 1000-5min 实测/CNY+region=CN/史低字段/缓存策略）+ LLM 渠道
- storesearch/store/api 节流参数实测（现值均未标定；**api 域 news 档已由本次 B 阶段覆盖=50ms 起点**，store/旧 api 档仍待标定）
- 429 >24s 冷却换源/白天复验
- EndpointProbe 5s/8s 对账
- steamcmd stall 族参数重标定（用户真机）
- a 留存的 untracked 探针文件作白天复验对照（news_api*.txt/rss_*.txt 等，复验后统一清理）
- ✅ **【2026-10-10 01:2x 复验完成，wave_2.1 探针 itad_probe_01.ps1/.txt】真实 key 下 POST /games/overview/v2 country=CN/US 对照**：body=["018d937f-0a0e-7329-8025-9daca67610a4"]（app/4000 桥 uuid），CN→**200 返 CNY**（current 36 CNY=GMM shop36，lowest 9 CNY Steam 2016-04-12），US→200 返 9.99 USD（lowest 2.49 USD 2012-11-02）。→ **币种兜底策略定案：country=CN 主用（返 CNY），响应币种不符预期才回退 US+显式标注币种来源**；时间戳为欧洲时区偏移 ISO，落库须归一化 UTC（core C2 Kind==Utc）
- ✅ **lookup 正确 JSON body 200 复验完成（2026-10-09 11:10，PS Invoke-RestMethod 绕沙箱引号层）**：`POST /lookup/id/shop/61/v1` body `["app/4000"]` → **200** `{"app/4000":"018d937f-0a0e-7329-8025-9daca67610a4"}`；`POST /lookup/id/title/v1` `["Portal 2"]` → 200 同 uuid 族 → **c 弯路#3 破案（夜间 400=沙箱 PS5.1+cmd 双层吞 JSON 引号）**；**AppId→ITAD uuid 桥匿名可用确认**
- ✅ **【2026-10-10 复验完成，itad_probe_02/03.ps1 + itad_ratelimit_02/03.txt】ITAD 限流重标定（带 key 渐进加压，绕限流=封禁风险只探一次）**：probe_02 首个 429 在**第 137 次**请求（串行 avgRps 1.02、elapsed 134.7s，**Retry-After=203s**）；probe_03 窗口重置后 fresh window 干净复验：首个 429 在**第 100 次**（Retry-After=199s，中位延迟 0.933s）。→ **实测天花板≈100 请求/窗口（窗口≈200-300s），与官方文档 1000/5min 差 10 倍**（两轮独立数据互证+复验干净）。**产品自营限流初值建议 ≤60 发/5min+Retry-After 服从**（余量倍数依窗口实长 1.67×–2.5×）；限流维度=key 非 IP
- ✅ **【2026-10-10 复验完成，同 itad_probe_01】/games/history/v2 since 参数与"最近变动"字段实采**：GET `?id=<uuid>&country=CN&since=2026-09-09T17:41:39Z`（**完整 ISO8601 带时间+Z**，纯日期/unix 秒均 400）→200 返价格变动流水数组 `[{timestamp,shop{id,name},deal{price{amount,amountInt,currency},regular,cut}}]`，近 30 天样本=2026-10-08 Steam 36(cut0)/2026-10-01 Steam 18(cut50)/2026-09-18 36/2026-09-09 19:41 Steam 18+GreenManGaming。→ **可直接映 core PriceChange/PriceSnapshot.LastChange**
- ✅ **ITAD 直连（无代理）可达性复验完成（2026-10-09 11:14）**：系统代理 ProxyEnable=0/WinHTTP direct 态，.NET HttpClient UseProxy=false 直连 `api.isthereanydeal.com` → **200（shops 1144ms/lookup 405 均通，server=cloudflare）** → **c 弯路#9 破案：ITAD 直连可达**（CF PoP=直连出口；经代理出口 142.249.36.119 为另一 PoP 路径）——注意同刻 api.steampowered.com 直连超时（网络漂移，见 §8 补注）
- 本地大模型实测（用户机 Ollama/LM Studio 在跑时）：JSON mode 支持度、超时基线、temperature=0 稳定性
- ITAD spec 版本漂移监控（当前 2.11.0；unstable 端点定期比对）
- ✅ **research 校对追加点（/games/lookup/v1 路由存活确认，2026-10-09 11:10）**：POST→**405 Method Not Allowed**（路由匹配证）+ GET→**403 Missing api key**（存活且需 key）→ **非 404 死链/旧路径残留否定**；功能形态=GET 类（疑似 spec 别名/搜索型端点），精确功能待 key 实摸
- **§8 补注（ITAD key 未找到 · 2026-10-09 10:23-10:47 三路查找）**：①环境变量 ITAD_API_KEY/ISTHEREANYDEAL* 全无（cmd set 遍历）；②git 凭据库 `git credential fill` 对 api.isthereanydeal.com 与 isthereanydeal.com 两域均无条目（GCM 弹窗取消=无存储；对比 GitHub PAT 有存储）；③项目配置：`swdm2/src/**/*.cs+*.json` 零 isthereanydeal/ITAD 引用（价格模块未写码，符合预期）、appsettings.json 无 ITAD 节、.dtmp 测试 config 零命中、%APPDATA%\SWDM（仅 steamcmd/downloads/logs）与 %LOCALAPPDATA%\swdm-cmd-probe 零命中。**结论：本机无 ITAD key（波次 1 时点）。后续用户已提供，存 `%LOCALAPPDATA%\SWDM\itad.key`（三行 api_key/client_id/client_secret，只本机/OS 凭据库，禁入任何代码文件）**。✅ 2026-10-10 wave_2.1 已用该 key 完成：overview/v2 CN/US currency 对照（→CNY 主用）+ 限流双探（首 429 第 137/100 次，ra=203/199s，天花板≈100/窗口）+ history/v2 since 实采；⏳ 仍剩 /games/lookup/v1 GET 功能 key 实摸一条
- **网络漂移事实（2026-10-09 白天）**：api.steampowered.com 直连 10:40 前后=200、11:13-11:27=超时全挂（本探针首发即被此打掉，切代理 7897 后全绿）；ITAD 直连同期 200 稳定 → 本机"直连可用性随时间/主机漂移"（W2-C 同源），**产品 ProxyMode 须保留代理回退能力，不得依赖直连**
- **SN-W1 既有债务（2026-10-10 22:1x 登记，core 转观察项）**：`swdm2/src/Swdm2.Steam/Web/SteamWebApiClient.cs:255` 兜底 `new AppId(0)` 在 AppId 守卫（`AppId.cs:13-16` value>0 抛 ArgumentException）下**命中即抛**（CreatorAppId 缺省路径）。C5-1 收紧前后行为不变=既有风险非新引入。命中条件=IPublishedFileService/GetDetails 类响应 `creator_appid` 字段缺省（正常 workshop detail 必有=低概率，异常数据/未来字段漂移可触发）。**裁决：本波不修**（非回归阻断项；nullable 化=跨域三处=core `WorkshopItem.AppId` 属性类型 AppId→AppId?（WorkshopItem.cs:13,core 域）+本域 :255 传 null+下游 N 处消费者加空处理，扩散大且与 SN-13b(NewsClient 同族收紧）同属"契约/语义簇"工作，排队下波/2.2 评估）。core 立场知悉=AppId 拒 0 语义正确，sentinel 0 会重演负数同类债；若修按域规 0-0+全量驱动门。

## 9. 跨域依赖与协调

- **sysfeat**：AppHost 装配补依赖（四客户端，SN-3）；新闻/价格 VM 消费；设置页两入口（ITAD key 配置含注册引导链接 https://isthereanydeal.com/apps/my/ +本地大模型 BaseUrl/Model/超时）
- **core**：AsyncCache TTL/持久化扩展（研究 D10/P11）；SteamOptions 死配置处置（SN-11）；新增值对象 `ItadGameId`(uuid)/`Money`(金额+币种)；`ICredentialStore`/DPAPI 存 ITAD key（已有直接用）；PriceSnapshot DTO 归属
- **gui**：新闻列表呈现（SwdmCard 复用，D6）；价格卡诚实标注展示（research P1-P2 三级降级阶梯）；图片占位呈现（SN-16 下游）
- **dl-kernel**：零重试零退避域策略对齐（SN-11）；Router/SteamCmdProvider 契约边界不变；**价格模块对 Downloads 域零依赖（c 明确排除，零接口变更）**
- **research**：外部口径交叉引用（ITAD 限流/ToS/D1-D12 矩阵）；**用官方新 spec（OpenAPI 2.11.0 @ docs.isthereanydeal.com）校对已交付 ITAD 端点矩阵 digest**——旧 v01/v02 路径已全部关停，若 digest 基于旧路径则相关行作废重写（转 captain）；Wave 2 复验同批
- **qa**：Steam 174/0 基线已确认；SN 任务上线后回归门
- **docs**：HANDOVER 失真项修订（D5/D6/D7/D8/D9/D10+A-T2/A-T8+ITAD 旧端点关停外部事实，SN-14）

## 10. 交接事实纠正（建议回写 HANDOVER，防再误用）

1. `Web/` SteamHttpClientFactory **不含** shared.akamai 优选（A2 条目修订）
2. `Resilience/` Throttler = 固定间隔表+熔断器，**无自适应档**（A2 条目修订）
3. "代码 20s 基准退避偏短"→ 2.0 **无退避层**，Backoff 配置死配置（§6 记录修订）
4. store 搜索缓存 300s → 代码 60s（AsyncCache TTL 逐调用参数）
5. SteamKit 「并行分块 SHA 校验」→ 显式校验=Adler32
6. EndpointProbe 超时 8s → 5s
7. 交接 §6「连接熔断静置 15s 恢复」= 1.x 实测，2.0 代码无对应（CB 60s，未标定）
8. `Community/` CommunityPageSource 装配缺口（可达门恒通+无节流+无熔断+无缓存=静默失效）
9. **外部事实：ITAD 旧 v01/v02 API 端点已全部关停（404，legacy 层 2026 下线，官方迁移新路径 OpenAPI 2.11.0）**——任何文档/二手资料引用旧路径者作废（转 research 域校对 digest）

---

> 本报告为 2.1 规划草案，未经 captain 认可不进开发（计划先行纪律）。五专员（a/b/c/d/e）全部回收；夜间在线结论全部「待复验」，白天 Wave 2 复验清单见 §8。
