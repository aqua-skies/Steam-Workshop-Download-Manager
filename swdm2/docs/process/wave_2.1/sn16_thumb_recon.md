# SN-16 跨域对账结论 · 缩略图三通道规格的网络契约面

- **对账对象**：gui-lead-v2（基于 `swdm2/docs/design/thumb_3channel_spec.md` G-R02 合并正本 279 行）
- **对账方**：steamnet-lead-v2（网络交互域）
- **转办**：captain（team-message a232e25d 第 2 条）——结论经 captain 交换，我域不直改 gui 域文件
- **日期**：2026-10-10

## 1. 边界确认（网络域做什么、不做什么）

| 职责 | 归属 | 事实基座 |
|---|---|---|
| 缩略图 URL 供给（PreviewUrl / TinyImage） | **steam-net** | `CommunityWorkshopBrowseSource.cs:186`（社区 HTML 解析 PreviewUrl）、`StoreSearchWorkshopBrowseSource.cs:155`（TinyImage=CDN 网络图）；`WorkshopBrowseEntry.cs:8` 注释 tiny_image 方形裁剪源 |
| HTTP 通路策略（直连/代理/超时/节流/熔断/HTTP 缓存） | **steam-net** | ProxyMode / CommunityPageSource 可达门 S4 / ThrottleBuckets / RS-2 熔断候选 {阈值3,冷却30s} |
| 图片**字节**下载+解码+渲染+图片磁盘/内存缓存 | **gui**（ThumbnailImage 承载器） | 规格自认 §1.3「承载器内异步加载 BitmapImage」 |

**边界结论**：三通道规格 §1.3 的网络图加载若用 WPF 原生 `BitmapImage`（规格 §2 对照条目 5 的"后台线程 BitmapImage"），**不经我域 HttpClientFactory 与 ProxyMode**——这是本对账的核心风险点（§2）。

## 2. 关键契约发现：通路策略可能被原生 BitmapImage 绕过

- **拓扑事实**（规则层）：`store.steampowered.com` 系主机直连可用（200，但漂移，须保留代理回退）；**`steamcommunity.com` 必须走 127.0.0.1:7897**。
- 风险：PreviewUrl 来自 steamcommunity HTML，其图片主机多为 `cdn.akamai.steamusercontent.com` / `shared.akamai.steamusercontent.com` / `community.akamai.steamstatic.com` 等 CDN——**这些主机本机是否可直连尚未白天实测**（规格 §0 记"steam-net 域 shared.akamai 优选无实现=弯路嫌疑"，同源）。
- **诉求（向 gui-lead-v2 提出的契约要求）**：
  1. 若承载器用原生 `BitmapImage` 直连，需先白天实测缩略图 CDN 主机的直连可达性（我域可代测，见 §4）；
  2. 若任何缩略图主机不可直连或漂移，承载器必须改为**从 `AppHost.HttpFactory` 取 HttpClient 下字节**（带 ProxyMode 通路策略+超时+节流桶），再 `BitmapImage(Stream)`——否则可达门 S4、代理、超时、熔断全部被绕过，"失败可感知"的诚实降级也无从归因；
  3. 字节路径下的缓存键（URL 哈希）与规格一致，我域不持有图片缓存。
- **代测承诺**：我域可对浏览页真实条目的 PreviewUrl/TinyImage 主机做直连+代理双路白天取样（HEAD/GET 200 率），作为 D10 前置与通路裁决输入。

## 3. D3（回退链条目级化 PreviewFallbackUrl）我域结论

- 同意条目级 fallback 字段落在 **`WorkshopBrowseEntry`**（我域，`Workshop/WorkshopBrowseEntry.cs`）为可空 `PreviewFallbackUrl`。
- 填充策略两选一（需 gui/sysfeat 定）：
  - A：社区源解析时补填（社区页有头像/小图 fallback，需白天实采确认字段存在）；
  - B：browse pipeline 级映射（社区 PreviewUrl 主源失败→store TinyImage 第二源），复用现有两真源，但需 store 侧 appid 关联（本质=规格 §0"两真源是 pipeline 级而非条目级"现状）。
- **倾向 B 优先**：符合精简原则（不加字段先复用现有两源）；仅当白天实测证明 store 关联不稳定再改 A。
- 若定 A，`PreviewFallbackUrl` 作为 SN-13 同批或紧邻波次交付（不混入当前 wave-D/E 两 successor 的 scope）。

## 4. IA 契约映射（规格 §5.2）我域确认

- 图片磁盘缓存 URL 键=内容寻址，切游戏不失效——**确认与分区缓存分层正交**；我域 HTTP 缓存（browseCache/detailCache 键含查询参数）与图片缓存键空间不重叠，不会误清。
- 在途请求取消：我域 `FetchAsync(query, ct)` 全链支持 CancellationToken；图片层"回调前校验条目/游戏 id"属 gui 职责，但**字节路径（走 HttpClient 时）会自然收到 ct 取消**——这是 §2 诉求 2 的又一理由。
- 幽灵图片防护=幽灵上下文的视觉等价物，gui 侧校验即可，无需我域新增。

## 5. 纯 gui 域裁决项（无契约面，不表态）

- D5 交叉淡入 / D4 槽位口径 34/48/64 / D6 通知分级 / D11 占位图策略 / D7 TTL 7 天直采——均无我域依赖（URL 供给不变），讨论组裁决。

## 6. 一句话总结给 gui-lead-v2

> steam-net 供 URL（不改）、定通路（直连/代理/超时/可达门/熔断）；图片字节下载若走原生 BitmapImage 直连，必须先白天实测缩略图 CDN 主机可达性，不可直连或漂移则必须改走 AppHost.HttpFactory——否则网络域的可达门/代理/熔断全部被绕过且失败无从归因。D3 倾向 pipeline 级复用两源（B），条目级字段（A）作备选，由 gui/sysfeat 定。
