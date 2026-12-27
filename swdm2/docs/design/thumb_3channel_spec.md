# SWDM 2.1 · G-R02 缩略图三通道规格（合并正本 · canonical）

- **任务**：G-R02（R2=用户原始 UI 指令第 2 条「工坊条目必须有缩略图/图标」的 2.1 补齐任务；DEV_PLAN_2.1 v1.1 §3.5 gui 域 G-R02 行）
- **性质**：交讨论组三原则（精简 / 用户体感 / 基本功能）评审的**规格裁决稿**，不写产品代码、不代讨论组做最终决定
- **合并执行者**：gui-r02-merge（gui-lead-v2 下属 G-R02 两稿合并专员，2026-10-10）
- **日期**：原稿两份均 2026-10-09；本合并正本 2026-10-10
- **合并来源**（两稿内容一致、不互斥，sole 真源归一于此）：
  1. `swdm2/docs/design/thumb_3channel_spec.md`（A 稿；G-R02 专员，parent 会话 de81bb1b；七节俱全）
  2. `swdm2/docs/process/takeover_2.1/gui_r02_spec.md`（B 稿；gui 域波次 1 执行者，captain 会话 session-3d8ba877 派单；补 MyImage.vb 实测行号、显式化三裁决选项）
  - 来源注记（过程史实，不影响规格内容）：B 稿派单模式曾被用户 2026-10-09 11:24 纠正为越权（captain 不得自派开发/测试 agent）；本稿为文档类交付，落盘后归入合规 leader 路线处置。
- **输入**（两稿已全部核实读取）：
  1. `swdm2/docs/process/takeover_2.1/gui.md` §4 矩阵 R2 行（终判 v0.7，R2=**部分**）+ §4.2-4 遗留缺口 + §5.5 图片链路 CDN 事实 + §6.1 IA 重构 + §6.2 新闻模块
  2. `swdm2/docs/process/takeover_2.1/gui_pcl2_ref.md` §1.4 MyImage（E2 结论整理）
  3. **PCL2 源码实读**：`PCL2_ref\Plain Craft Launcher 2\Controls\MyImage.vb` 全文 156 行（2.13.1.1 快照，只读禁改，B 稿逐条补 file:line）
  4. `swdm2/docs/process/takeover_2.1/gui_inv_w2b.md` R2 节（wave2b 代码定点实证，file:line）
  5. `swdm2/docs/visual_system_2.0.md` §2.3：三通道原始规格=**line 284**、验收判据=**line 288**（任务书与 gui.md R2 行引 283/287 有 1 行偏移，两稿实测均以 284/288 为准，本文从之）
- **纪律**：设计对照——不照抄 PCL2 代码，只提炼规格；SWDM 与 PCL2 差异逐条标「直采」或「待重标定/自研」；所有数值参数标【起点值·待实测重标定】（经验复验纪律）；本文为讨论组裁决输入，**不代讨论组做最终决定**（三原则：精简 / 用户体感 / 基本功能）。

---

## 合并记录（MERGE LOG · 不静默丢弃任何一方条款）

**合并原则**：两稿一致处取更精确表述；不一致/单方条款全部保留并标注来源；分歧进入 `swdm2/docs/process/wave_2.1/gr02_merge_review.md` 评估表。

1. **一致处取更精确表述**（示例）：
   - 回退链第 4 环：A 稿「全链耗尽→错误 toast」；B 稿补「M8 toast 组件不存在则终端=Hint 横幅/Tooltip，D6 合并裁决」→ **取 B**（降级路径显式化）。
   - PCL2 MyImage 对照：A 稿仅二手结论；B 稿逐条补 MyImage.vb file:line（TTL=:10、缓存路径=:115、回退链=:123-153 等）→ **取 B**（对齐 gui.md §0 证据等级 1=代码位置）。
   - 承载器替换点：A「尺寸按 R12 §2.9 裁决另行处理」vs B「另处」→ **取 A**（更明确）。
2. **单方条款保留**（全部保留，不丢弃）：
   - ModListItem A/B 两案处置（A 稿 §3 全节，B 稿无）→ **保留为 §3**；B 稿 §4 三裁决选项中 ModListItem 处置依赖此两案（缺之 D8 无裁决基础）。
   - 骨架屏对照行（A 稿对照表行 7）→ **保留**；A 稿原引用「§6.6 A6」为**悬空引用**（两稿均无该节），合并时修正指向 §3（ModListItem 行高 42=天然骨架尺寸），并为该条款补立待裁决点 **D11**（占位图策略）。
   - WebP 兼容约束 + D10（B 稿新增）→ **保留**。
   - 三裁决选项结构（实现/裁剪/部分，B 稿 §4.1-4.4）→ **采纳 B 结构**；A 稿 §4.2 建议方案 1-4 内容并入选项三依据。
   - M4/M5 缓动域耦合（B 稿 §5.3）→ **保留为 §5.3**。
   - B 稿头部 captain 越权派单注记 → 压缩为来源注记保留（上）。
3. **两稿无实质冲突**（双方声明互为完整对齐版）：结构性差异=上述单方条款与表述精度差异，均按上表归一。

---

## §0 为什么需要裁决（现状判定摘要）

R2 终判 v0.7 = **部分**。代码实证（wave2b，均为 file:line）：

| 现状 | 证据 | 判定 |
|---|---|---|
| 槽位在位 | `WorkshopBrowsePage.xaml:147-158`（48×48 Grid，`Image Source={Binding PreviewImageUrl}`，无图=Border 占位"暂无封面"）；`HasPreview`=`WorkshopBrowseItem.cs:24-25` | ✓ 保留（升级路径） |
| 网络通道两条真源 | `CommunityWorkshopBrowseSource.cs:186`（社区 HTML 解析 PreviewUrl）、`StoreSearchWorkshopBrowseSource.cs:155`（TinyImage=CDN 网络图）；`WorkshopBrowseEntry.cs:8` 注释=tiny_image 方形裁剪源 | ✓ 在位（仅 WPF Image 原生行为） |
| 诚实占位 | SampleData `PreviewImageUrl=null`（`WorkshopBrowseItem.cs:91`） | ✓ 在位 |
| SVG 矢量通道 | App 层 grep `GeometryConverter` **零命中** | ✗ 未实现 |
| 本地位图通道（来源形态） | 零实现（SampleData=null 即占位，无本地路径来源） | ✗ 未实现 |
| 7 天磁盘缓存 | grep `ImageCache`/`PreviewCache` **零命中** | ✗ 未实现 |
| 失败回退组件 | 无（网络图失败=空白或破图，无 Fallback 链） | ✗ 未实现 |
| ModListItem 行组件 | `ModListItem.xaml:38-40` IconPresenter（"三通道，宿主页注入"）**无任何宿主**——全 App 零使用点（仅 obj 生成文件引用）；WorkshopBrowsePage 走内联 DataTemplate 不用它 | ✗ **死亡组件** |
| CDN 优选/回退 | App 层未发现任何实现（`gui.md` §5.5）；steam-net 域 shared.akamai 优选无实现=弯路嫌疑 | — 不依赖，另案 |

结论：§2.3 line 284 三通道规格**仅网络通道部分落地，且无缓存无回退**；line 288 验收判据因 ModListItem 零宿主**无法完成**。另有**渲染截图证据缺口**（gui.md §4.2-4：wave2c-1 已读 04 浏览页批次但未产出缩略图渲染结论，wave2c-2 详情页 9 张无封面无占位=R2 无升级证据）——2.1 须"真实条目走一次+读图"补齐。需要裁决的是：三通道哪些实装、哪些裁剪、缓存与回退链如何规格化、ModListItem 接入还是删减。

**槽位尺寸口径不一致（附加事实，须一并裁决）**：§2.3 line 277 行规格图标列=4px+34px；WorkshopBrowsePage 实装=48×48；R12 §2.9 规格=48×48 但实装 64×64（`gui_inv_w2b.md` R12 偏差 2）。三口径（34/48/64）需在承载器契约中统一（含 DPI 物理像素口径）。

---

## §1 三通道规格逐条（裁决稿正文）

**统一承载器契约（建议名 `ThumbnailImage`，讨论组可改）**：单一入口控件，消费一个可以是「SVG path 数据 / 本地路径 / http(s) URL / null」的来源字段，按**数据形态自动分流**到三通道；null 与全链失败终态=诚实占位（对齐现"暂无封面"样式，`text.tertiary`）。容器 Border 的 `CornerRadius` 绑 `swdm-Radius*` 令牌（R13 耦合见 §5.1）。替换 `WorkshopBrowsePage.xaml:149` 的裸 `Image` 为承载器；R12 默认游戏图标（`SphereHomePage.xaml:44-45` IconImage，64×64 CDN header 图）一并切换为同一承载器，尺寸按 R12 §2.9 裁决另行处理。

**范围边界**：本规格覆盖 R2 工坊条目、§6.2 新闻封面（16:9）、R12 默认游戏图标；**不覆盖** R14 球体贴图（现状=ImageBrush 首瓦片 KISS 单图起点，另案属球体域）。

### 1.1 通道一：SVG path 矢量

- **触发条件（数据形态）**：来源字段为 WPF 几何 mini-language path 字符串（如 `"M8 4L12 10..."`）或等价矢量定义。⚠ **现实供给缺口**：现有两条真源（PreviewUrl / TinyImage）均为位图网络图，App 层无任何 SVG path 数据供给路径——本通道实装=前瞻性投资（图标主题化/未来矢量图标源），**无触发数据=裁决裁剪候选**（§4 待裁决点 D1）。
- **渲染口径**：`GeometryConverter` → `Path.Data`，`Fill={DynamicResource swdm-IconBrush}`（或对应语义令牌刷）——**换主题即时变色**（visual_system §2.3 line 284 原文语义）。
- **缓存策略**：进程内字典，键=path 字符串规范形式；TTL=进程生命周期；淘汰=N/A（几何对象轻量）。磁盘缓存不适用。
- **占位与回退**：parse 失败（非法 path）→ 降级进回退链（→ 本地 Fallback → 占位 + toast）。
- **失败语义**：parse 异常捕获并归类（解析失败），不留空白 `Path`。

### 1.2 通道二：本地位图（来源形态，非网络缓存落盘）

- **触发条件（数据形态）**：来源字段为本地文件路径（`file:///`/绝对/相对 assets，如用户自定义封面、mod 本地预览图）。⚠ **现实供给缺口**：当前生产路径零本地来源（SampleData 即 null）。**概念边界（重要）**：本通道 ≠ 网络图 7 天磁盘缓存——后者是网络通道的存储层，仍是网络通道。
- **渲染口径**：`BitmapImage`，`BitmapCacheOption.OnLoad`（避免文件句柄锁死）+ `Freeze()`（跨线程可用），UI 线程外创建（PCL2「非 UI 线程读盘」直采）。
- **缓存策略**：进程内 LRU，键=规范化绝对路径；TTL=进程生命周期（文件变更检测=可选 `LastWriteTime` 校验，起点=不校验，KISS）；淘汰=内存 LRU。
- **占位与回退**：文件缺失/格式不支持 → 降级进回退链（→ 本地 Fallback → 占位 + toast）。
- **失败语义**：`FileNotFound`/解码异常归类（本地缺失/损坏），不留空白 `Image`。

### 1.3 通道三：网络图（核心通道，R2 收口主力）

- **触发条件（数据形态）**：来源字段为 http(s) URL（PreviewUrl 社区源 / TinyImage Store CDN / Steam header.jpg 等）。
- **渲染口径**：`Image` 控件 + 承载器内异步加载；**后台线程创建 BitmapImage + Freeze**（非 UI 线程读盘直采 PCL2，MyImage.vb:88-89/123-153 实证）；**`DecodePixelWidth`=目标槽位物理像素**（48×48 槽位禁止全分辨率解码 512×512 浪费内存，1000+ 项虚拟化下列表内存关键——自研项，起点=按目标物理像素，待实测）；落盘缓存命中时同路径出图（缓存即本地文件，走同一后台读盘路径）。
- **缓存策略**：
  - **键算法**：规范化 URL（去无关 query 参数、统一 scheme/host 大小写、去 fragment）+ 版本前缀（`v1/`，防规格变更后旧缓存误命中）+ 确定性哈希（算法起点=SHA-256 hex 截断，备选 FNV-1a/xxHash）。需求=确定性、跨会话稳定、低碰撞。**自研，不照抄 PCL2 `GetStableHashCode`**（VB 实现与 .NET 字符串哈希历史耦合，且非密码学稳定，见 §2 对照条目 2）。⚠ 键仍是 URL 哈希而非内容寻址：URL 指向的资源可能换内容（Steam 封面被作者替换），TTL 即接受最长 7 天陈旧的语义（与 PCL2 同口径）。
  - **TTL**：**7 天，直采 PCL2 MyImage**（`MyImage.vb:10` `FileCacheExpiredTime = New TimeSpan(7,0,0,0)`；命中且 `(Now-LastWriteTime)<TTL` 直接出图不刷新，`:117-119`；落地后按经验复验纪律可再实测调整；先问"能否更长"——mod 封面变化敏感度低；**具体值归讨论组裁决 D7**）。
  - **淘汰**：PCL2 无对标（MyImage.vb 仅 TTL 过期判断，无配额/LRU/启动扫描）=**自研**：磁盘配额上限【起点 256MB·待实测】+ LRU（按最后访问时间）+ 启动期扫描删过期文件；内存层=进程内 LRU【起点 ≈128 张·待实测】。
- **三态视觉规格（加载/占位/失败）**：
  - **加载态**=占位（NoIcon 语义，对齐现有"暂无封面" Border，`WorkshopBrowsePage.xaml:151-157` 样式，`text.tertiary`）。
  - **成功态**=出图（可选交叉淡入，见 §1.5）。
  - **失败终态**=占位，与"暂无封面"同形（**禁止空白 Image、禁止破图图标静默**）——对齐 `gui.md` §6.3 措辞纪律与 EnrichDetailAsync 诚实先例：**禁止静默吞错假装有数据**。
- **占位与回退顺序**（任务指定顺序逐条）：
  1. 加载中 = 占位（同上三态规格）。
  2. 主源（http Source）失败 → **http 第二源**（`FallbackSource` 语义直采 MyImage.vb:51-59/128-131；⚠ 现状两真源是 browse-pipeline 级而非条目级——条目级回退需数据层扩展 `PreviewFallbackUrl` 字段，跨域 steam-net/sysfeat，见待裁决点 D3）。
  3. 第二源失败 → **本地 Fallback**（内置兜底占位图资产：几何图标或"暂无封面"图，本地通道出图）。
  4. 全链耗尽 → **错误 toast**（M8 toast 组件不存在则终端=Hint 横幅/Tooltip，与 D6 合并裁决）。
- **失败语义（诚实降级，不空白）+ 通知分级**（耦合 M8 toast 组件裁决，`gui_pcl2_ref.md` A3 M8："SWDM 无 toast 组件须新建，三原则讨论组裁决"）：
  - 列表场景（30 条浏览页）：**聚合通知**（页顶 Hint 横幅，warning 语义，"部分封面加载失败·原因"），**禁止逐条 toast 轰炸**；
  - 详情/单图场景（R12 默认图标、新闻大图）：即时 toast + 失败原因可及（Tooltip/状态附属）。
  - 错误分类映射 Hint 语义档（visual_system §2.2 系列）：网络失败=warning；缓存损坏/解析失败=error；附原因摘要（对齐 PCL2 `Ex.GetDisplay` 真实异常摘要精神——但其属 MyPageRight 加载态组件而非 MyImage，本文仅采其"真实摘要"语义）。

### 1.4 回退链总览（一张图口径）

```
来源字段 (SVG path | 本地路径 | http URL | null)
  ├─ null                      → 占位"暂无封面"（诚实，非失败）
  ├─ SVG path   → [通道1] parse 失败 ─┐
  ├─ 本地路径   → [通道2] 缺失/损坏  ─┤
  └─ http URL   → [通道3] 主源失败 → http 第二源 → 本地 Fallback → 占位 + toast
                                   （命中 7 天磁盘缓存 → 直接出图，可选交叉淡入）
```

### 1.5 交叉淡入（SWDM 独立增量，非 PCL2 项）

PCL2 MyImage **无淡入**（MyImage.vb 全文零透明度动画/零 Opacity 引用，B 稿源码实读）。SWDM 建议独立增量：缩略图到达后 **150-200ms 淡入**【起点值·待实测】。**硬约束**：与 `StaggeredEntrance`（25ms 交错 / 总 400ms 封顶）叠加后，列表行入场总时长 **≤400ms 封顶须实测验证**——淡入锚定于"图片加载完成"而非"页面入场"，若图片在行入场期间到达，淡入须被行入场吸收（同帧起或推迟至行入场结束），不得顶破封顶（`gui_pcl2_ref.md` §1.4 "须与交错封顶叠加实测"）。常量落点=`Ui/Themes/Common.xaml:28-49` 单一事实源。

---

## §2 PCL2 MyImage 对照表（源码实读 · MyImage.vb 逐条带行号）

PCL2 事实（`Controls\MyImage.vb`，只读快照 2.13.1.1）：7 天 TTL + 稳定哈希键 + NoIcon 占位 + `{Source, FallbackSource}` 顺序回退链 + 非 UI 线程读盘；**无淡入**；**无骨架屏**（§1.3 同源记录）；淘汰策略未实现（仅 TTL 过期判断）。

| # | 对照项 | PCL2 MyImage（file:line） | SWDM 规格（本稿） | 裁定标记 |
|---|---|---|---|---|
| 1 | 磁盘缓存 TTL | `:10` `FileCacheExpiredTime = New TimeSpan(7,0,0,0)` **7 天**；命中且 `(Now-LastWriteTime)<TTL` 直接出图不刷新（`:117-119`） | 7 天（起点值；具体值与"能否更长"归 D7 讨论组裁决） | **直采**（起点值，落地后可实测调） |
| 2 | 稳定哈希键 | `:115` 缓存路径=`{PathTemp}MyImage\{Source.GetStableHashCode()}.png`（不缓存时尾部加 UUID 防冲突） | 规范化 URL + 版本前缀 + 确定性哈希（SHA-256 起点待选，备选 FNV-1a/xxHash） | **自换一致哈希·不照抄**（`GetStableHashCode` 与 .NET 字符串哈希历史耦合，非密码学稳定）【算法待重标定】 |
| 3 | 占位 | `:72` `LoadingSource` 默认 `pack://application:,,,/images/Icons/NoIcon.png`（加载中图）；`:121` 未命中缓存先显 LoadingSource | 语义直采 NoIcon；视觉对齐现"暂无封面"（48×48 Border，`text.tertiary`，`WorkshopBrowsePage.xaml:151-157`） | **直采（视觉本地化）** |
| 4 | 顺序回退链 | `:51-59` `FallbackSource`（第二图片源）；`:128-131` `NetDownloadByLoader({Source, FallbackSource}...)` **双 http 源顺序回退**；`:140-151` 链耗尽→本地 Fallback 图（若 IsLocalFallback）或 Logger.Error Toast | 语义直采并**扩展**：http 主源→http 第二源→**本地 Fallback**→**错误 toast/Hint** | **直采语义+SWDM 扩展**（第 3/4 环=新增，待裁决） |
| 5 | 非 UI 线程读盘 | `:88-89` `New MyBitmap(value)`「先触发可能的文件读取，尽量避免在 UI 线程中读取文件」+ `RunInUi` 派发；`:123-153` 整个下载/回退流程在 `RunInNewThread(..., ThreadPriority.BelowNormal)` | 后台线程 BitmapImage+Freeze（加 `BitmapCacheOption.OnLoad` 防文件句柄锁死） | **直采** |
| 6 | 淡入 | **全文件零淡入**（无任何透明度动画；MyImage.vb 无 Opacity 引用） | SWDM 独立增量 150-200ms【起点值·待实测】 | **独立增量**（须与 StaggeredEntrance 25ms 交错/400ms 封顶叠加实测，见 §1.5） |
| 7 | 骨架屏 | **无对标**（MyImage 加载中=NoIcon 图，非轮廓骨架） | SWDM 维持自研（ModListItem 行高 42 双行轮廓=天然骨架尺寸，见 §3）；加载中占位=NoIcon 或升级骨架——**占位图策略归 D11 裁决**（合并新增，见合并记录 2） | **自研·待裁决**（是否升级为骨架） |
| 8 | 缓存淘汰 | MyImage.vb **未实现**（仅 TTL 过期判断，无配额/LRU/启动扫描） | 磁盘配额【起点 256MB·待实测】+LRU（最后访问）+启动期扫描删过期；内存 LRU【起点 ≈128 张·待实测】 | **自研**【配额/容量起点值待实测】 |
| 9 | 错误语义 | MyImage 链耗尽=NoIcon 静默 or Logger.Error Toast；真实摘要+重试在 MyPageRight 加载态组件（gui_pcl2_ref §1.3，非 MyImage） | 占位不空白（同源）+原因可及+toast/Hint 分级（列表场景**聚合横幅**禁止逐条 toast） | **部分对标**（诚实精神同源，通知层=SWDM 增强） |
| 10 | 解码尺寸 | MyImage.vb 未提（全分辨率 MyBitmap） | 按目标槽位物理像素解码（`DecodePixelWidth`）——1000+ 项虚拟化下列表内存关键 | **自研**【起点值待实测】 |
| 11 | 支持 WebP | `:30-31` 注释"支持 WebP 格式" | WPF 原生 WebP 不支持→需解码器或转码；列为兼容性待裁决点（D10） | **SWDM 新增约束**（PCL2 VB 栈自带 WebP 支持，WPF 栈需自备） |

**设计对照结论**：直采 3 项（TTL / NoIcon 语义 / 后台读盘），语义直采+扩展 1 项（回退链），独立增量 1 项（交叉淡入），自研 5 项（键算法 / 淘汰 / 解码尺寸 / 骨架屏 / WebP 兼容约束），不照抄 PCL2 代码——仅提炼规格（设计对照纪律）。

---

## §3 ModListItem 零宿主处置选项（A/B 两案）

事实基座（wave2b）：`ModListItem.xaml:38-40` IconPresenter 注释"三通道，宿主页注入"但**无宿主**；全 App 零使用点（仅 obj 生成文件引用）；WorkshopBrowsePage 走内联 DataTemplate 不用它；其 §2.3 全套规格（42 行高/勾选竖条双段生长/悬停浮层/行内按钮组，visual_system §2.3 line 277-283）**从未在真实页面出现**——违反"非必要不添加/添加必须有效"纪律（用户 2026-10-04），§2.3 line 288 验收判据无法完成。耦合点：`gui_pcl2_ref.md` A3 **M7**（MyListItem 行级悬停→"ModListItem 零宿主死亡组件接入或裁剪"）与 `gui.md` §6.2 新闻模块复用决策（"新闻列表若用 ModListItem=接入机会"）。

### A 案：接入（作为新闻/工坊列表行模板复活）

- **内容**：ModListItem 升格为共享行组件：工坊浏览（替换 `WorkshopBrowsePage.xaml:147-164` 内联 DataTemplate）+ §6.2 新闻列表行（复用 WorkshopBrowsePage 70-80% 模板时的行件）；IconPresenter 接通 `ThumbnailImage` 承载器=三通道宿主落地；按 M7 落行级悬停（背景气球/按钮组/padding 展开）。
- **工作量**：中-大。IconPresenter 宿主接线 + 内联模板替换（触及已实现 R3 标题链与部分 R2 槽位=回归面）+ §2.3 行交互子集实装（勾选竖条、悬停浮层现仅有动画常量，见 `gui.md` §5.4 债#16 PlayCheckGrow 近似）+ 新闻列表 VM 联调。
- **风险**：① 回归已实现代码（R3 已实现、R2 槽位在位=动刀工作面）；② §2.3 全套中新闻/工坊行**实际不需要**的子集（勾选竖条？行内按钮组？）=范围蔓延嫌疑，与"非必要不添加"冲突——须先裁剪再接入；③ 两个消费者不同槽位口径（48×48 方形 vs 16:9）须承载器统一或分立（待裁决点 D4）。
- **跨域依赖**：sysfeat（新闻列表 VM）、IA（L1 游戏主页分区承载，§5.2）、M7 裁决。
- **收益**：三通道宿主落地一次覆盖两个消费者；行交互体感对齐 PCL2 M7 谱系；§2.3 line 288 验收判据重新可达。

### B 案：删减（按三原则处死死亡组件）

- **内容**：删除 ModListItem（+其动画/测试）；三通道规格以**轻量承载器**（`ThumbnailImage` 控件或 attached behavior）形态落地，被现有内联 DataTemplate 直接消费（`WorkshopBrowsePage.xaml:149` 一行替换）；行交互（悬停浮层等）按现状内联样式保留，不实装 §2.3 全套。
- **工作量**：小。删组件+承载器+缓存/回退实装；不触及页面级模板结构。
- **风险**：① §2.3 行规格（42 行高/双段生长等）沉淀作废，新闻模块若日后需要富行须重建；② 现有内联模板的行交互保持现状（无悬停气球等为体验缺口——但用户体感在准则是"有缩略图+不空白"优先）。
- **跨域依赖**：无新增（承载器=gui 域自闭环）。
- **收益**：即时满足"添加必须有效"纪律；R2 收口路径最短（网络通道+缓存+回退=直击缺口）；§2.3 line 288 判据随组件删除而失效作废（须在 visual_system_2.0.md 修订记录中显式标注"验收判据随 ModListItem 处置同步作废/改写"——**这是 B 案的附带文档动作**）。

### 案件对照速览

| 维度 | A 接入 | B 删减 |
|---|---|---|
| 三通道宿主 | 一次到位（行件级） | 承载器级（轻量、内联可消费） |
| 回归面 | 大（触及 R2/R3 工作代码） | 小 |
| 体感上限 | 高（PCL2 M7 行交互） | 中（现状行样式） |
| 跨域依赖 | sysfeat + IA + M7 | 无 |
| 纪律吻合 | 须先裁剪 §2.3 非必需子集 | 直接满足"非必要不添加" |

---

## §4 讨论组裁决建议（三原则 · 不代决）

### 4.1 三原则逐条评估

- **精简**：网络通道+7 天缓存+占位+回退链=R2 的最小必要闭环（基本功能）；SVG 矢量通道与本地位图通道**零现实数据源供给**（§1.1/§1.2 供给缺口），实装=前瞻投资=非必要。M8 toast 组件不存在=错误 toast 终端依赖新建组件（若 M8 裁减则终端降级为 Hint 横幅/Tooltip，同体感）。
- **用户体感**：交叉淡入（150-200ms 独立增量）为"凝实质感"加分但非必需；失败聚合横幅（非逐条 toast）=体感与克制的平衡；用户应能得知失败原因（诚实降级≠静默）。
- **基本功能**：R2 用户原文=「工坊条目必须有缩略图/图标」——核心=网络通道（两条真源）+缓存（7 天）+占位+回退链（含失败不空白）。SVG/位图通道与 R2 原文的条目缩略图无直接对应。

### 4.2 三裁决选项（实现 / 裁剪 / 部分）

**选项一：实现**（三通道全量实装）
- 内容：SVG 矢量+本地位图+网络通道三通道全规格实装（含键算法/淘汰/解码尺寸/回退链/交叉淡入/toast 分级）+ ModListItem 接入（A 案）。
- 代价：工作量中-大；触及已实现 R2 槽位与 R3 标题链（回归面）；SVG/位图两通道**零现实数据源供给**，实装即前瞻投资；§2.3 全套行交互子集须先裁剪再接入。
- 三原则评估：精简 ✗（非必要项进范围）；用户体感 ○（上限高但 2.1 无数据可触发）；基本功能 ○（含可裁剪的冗余面）。

**选项二：裁剪**（仅网络通道 + 删减死亡组件）
- 内容：只实装网络通道（7 天缓存+占位+回退链+失败分级）；SVG/位图通道**从规格裁除**（visual_system_2.0.md line 284 同步修订"三通道→单通道"）；ModListItem 走 B 案删减；交叉淡入 2.2 再议或参数实测后锁。
- 代价：R2 收口路径最短直击缺口；§2.3 line 288 验收判据随组件删除作废（须显式修订记录）；日后新闻模块若需富行须重建行组件。
- 三原则评估：精简 ✓；用户体感 ✓（有图+不空白+失败可感知=体感核心）；基本功能 ✓（R2 原文最小闭环）。

**选项三：部分/分期**（一期网络通道 + 其余契约预留）【本稿推荐】
- 内容：**一期**=网络通道全规格实装（缓存 7 天直采+键自研+回退链+占位+失败分级）直击 R2 缺口（对应 A 稿 §4.2 建议方案 1）；SVG 矢量与本地位图通道**降级为契约预留**（类型分支与渲染口径写进规格文档，实装延后至出现真实数据源——不删规格条款、标"预留·待数据源触发"）；http 第二源落地（`(Source, FallbackSource)` 语义直采），条目级化所需数据层扩展（`PreviewFallbackUrl`）作为跨域任务向 steam-net/sysfeat 下单（对应 A 稿建议方案 4）；ModListItem 默认 B 案（删减+承载器路线），A 案仅在讨论组决定统一行组件时与 M7 合并启动且**必须先裁剪 §2.3 非必需子集**；交叉淡入=独立增量确认但参数落地后实测再锁（与 StaggeredEntrance 叠加 ≤400ms 为硬验收线；对应 A 稿建议方案 3）。
- 依据（三原则）：①**精简**——SVG/位图通道零供给（§1.1/§1.2 实证），一期网络通道=R2 原文最小必要闭环；M8 toast 不存在→错误终端降级 Hint（不新建依赖）；②**用户体感**——交叉淡入为"凝实质感"加分但非必需（PCL2 无淡入先例）；失败聚合横幅平衡体感与克制；③**基本功能**——R2 原文核心=网络通道（两真源）+缓存+占位+回退链（失败不空白），与原文"条目必须有缩略图/图标"直接对应。
- 与 DEV_PLAN 对齐：G-R02 行原文"三通道/缓存规格按三原则讨论组裁决（实现或裁剪）"——部分/分期正是"实现（一期网络通道）+裁剪（零供给通道降级预留）"的复合裁决，不越任务边界。

### 4.3 推荐结论

**推荐选项三（部分/分期）**。若讨论组倾向更激进收口，选项二为下限（完全裁掉预留）；选项一仅在 SVG 矢量源（如主题化图标库）进入 2.1 需求池后才重新评估。**本稿不代决**，裁决权在讨论组三原则评审。

### 4.4 待裁决点清单（D 编号，入讨论组议题）

- **D1** SVG 矢量通道：保留（主题化前瞻）or 裁剪/预留（零供给）？
- **D2** 本地位图通道：保留 or 裁剪/预留（零供给；注意与网络缓存落盘的概念边界已澄清）？
- **D3** 回退链条目级化：数据层新增 `PreviewFallbackUrl`（steam-net/sysfeat 跨域）or 单源+本地 Fallback 即可？
- **D4** 槽位口径统一：34（§2.3 行规格）/48（浏览页实装）/64（R12 实装）三口径归一（含 DPI 物理像素口径）+ 新闻 16:9 vs 方形是否同一承载器？
- **D5** 交叉淡入 150-200ms：独立增量确认 + 参数实测排期（Common.xaml 常量落点；与 StaggeredEntrance 叠加 ≤400ms 硬线）。
- **D6** 失败通知分级：列表聚合 Hint 横幅 vs 逐条 toast（建议聚合）；与 M8 toast 组件裁决**合并**（M8 若不建→终端=Hint/Tooltip）。
- **D7** 缓存参数：键算法选型、磁盘配额起点、内存 LRU 容量（全标起点值待实测）；**TTL 7 天直采或调长**。
- **D8** ModListItem A/B 裁决（与 §6.2 新闻模块决策、M7 合并）；若 B=visual_system_2.0.md line 288 验收判据作废/改写的修订动作一并确认。
- **D9** 缓存治理：设置页"清除图片缓存"入口是否纳入 2.1（R16/Settings 联动，精简原则下建议 2.2 再议）。
- **D10** WebP 兼容：PCL2 VB 栈自带（MyImage.vb:30-31 注释），WPF 原生不支持——工坊预览图若含 WebP，需解码器或服务端转码；列 2.1 兼容性待裁决项（数据源实际 MIME 分布白天取样后再定）。
- **D11 占位图策略（合并新增）**：加载中占位=NoIcon 对齐现状"暂无封面"，或升级为骨架屏（ModListItem 行高 42 轮廓=天然骨架尺寸，见 §2 表行 7/§3）？——A 稿骨架屏条款原悬空引用已修正，此条款无原 D 归属，合并时补立。

---

## §5 与 R13 / IA 重构 / M4-M5 的耦合标注

### 5.1 R13（gui 边缘圆弧连接）

- 三通道承载器容器 Border `CornerRadius` 绑 `swdm-Radius*` 令牌 = **R13 令牌消费的第一真实落地机会**（现状=零消费，SwdmCard 硬编码 5，`gui.md` §5.4 债#3）。
- 但**R13 独立裁决项不变**：令牌值（4/6/6/8）本身、SwdmCard 等既有组件改绑、全量消费审计、标量单源守护测试——均在 R13 任务域内，本规格仅提供消费落点与口径要求（48px 槽位建议消费 `swdm-RadiusMd` 级，最终值由 R13 定）。
- 若 ModListItem 走 A 案，其行容器 `ModListItemStyle`（visual_system §2.3 line 286/§3）悬停浮层 `CornerRadius 6`（line 279）同步消费令牌。

### 5.2 IA 重构（§6.1，游戏为中心）

- **列表承载位置**：工坊/新闻缩略图列表将挂在 **L1 游戏主页分区**（tabs/横条，GameId 参数化页面，不上全局导航）——承载器/行模板必须是**GameId 参数化可复用**契约，不能写死全局导航上下文。
- **与分区缓存失效契约（§6.1 架构契约 2）正交互补**：URL 键的磁盘缓存是内容寻址——切换游戏（CurrentGame 变更）时**图片磁盘缓存不应失效**（同一 mod 封面跨游戏复用，省流量）；失效的是 VM 层条目集合。两者分层须在实现契约中显式写明，防止误把图片缓存随分区缓存一起清。
- **在途请求取消契约（§6.1 架构契约 3）映射到图片层**：网络图加载回调前**校验条目/游戏 id**，防止快切游戏时旧上下文图片回调写回新页面（幽灵图片=幽灵上下文的视觉等价物，最危险隐蔽 bug 类同源）。
- **返回栈区域语义（§6.1 契约 1）不受图片层影响**，但聚合失败横幅须随页面退场清理（绑 PageBase 状态机生命周期，勿泄漏跨页 Hint）。
- **§6.2 新闻模块**：封面 16:9 锚点（懒加载+fallback，C6）直接消费本规格回退链——D4 槽位口径裁决为本规格与新闻模块的共享输入。

### 5.3 M4/M5 缓动域（本波同域兄弟任务）

- 交叉淡入（D5）若落地，缓动应消费 **SwdmFluentEase（OutFluent 平价，PCL2 AniEaseOutFluent）**——M4/M5 自研缓动函数类（`Ui/Controls/SwdmOutBackEase.cs` 等价 `1-(1-t)^P·cos(1.5πt)`）已由前序执行者交付；图标出现/占位切换如有回弹需求消费 SwdmOutBackEase。
- ⚠ 本波 M5（SwdmFluentEase / SwdmFluentWithInitialEase）经历派单路线冲突（captain 越权派单被用户 11:24 纠正）+ 临时文件被 reconciliation 删除，状态以 repo 实测为准；落地需经合规 leader 路线重新派单（详见波次报告）。

---

## §6 验收判据建议（裁决后实施用）与遗留闭环

实施验收（逻辑层+读图双轨，用户读图纪律 2026-10-09）：

1. 通道分流断言（给定数据形态→正确通道，含 null→占位，逻辑测试）。
2. 缓存行为：TTL 边界（7 天±）、键跨会话稳定、配额 LRU 淘汰（伪时钟）。
3. 回退链全路径：主源失败→第二源→本地 Fallback→toast/Hint，每支路断言**终态不空白**。
4. 1000+ 项虚拟化下：后台解码、按目标像素解码、行内零 UI 线程阻塞、滚动帧率（§2.3 line 288 判据⑤ 的同型口径）。
5. 交叉淡入与 StaggeredEntrance 叠加 ≤400ms 封顶（AnimationFrameSampler 采样）。
6. **真实条目走一次+读图**（R2 遗留缺口 `gui.md` §4.2-4 闭环）：e2e 浏览页 04 批次缩略图渲染读图结论（提示词含"真实地客观地判断美观性；写出改进方向"）。
7. GUI 外观项一律经读图引擎或用户验证；读图不可读→重试多次（间歇性）→集中 `shots_unreadable/` 同款流程+报告写明位置。

**遗留闭环说明**：若 D1/D2 裁剪 SVG/位图通道、或 D8 选 B 案，则 `visual_system_2.0.md` §2.3 line 284/288 的原始规格须由对应任务做**修订回写**（标注裁决结论与日期），本裁决稿仅为输入，不自动改写原文档（原文=用户可追溯的真源）。

---

## §7 证据索引

| 事实 | 出处 |
|---|---|
| R2 终判=部分+缺口清单 | `takeover_2.1/gui.md` §4 矩阵 R2 行（终判 v0.7）、§4.2-4 |
| 槽位 48×48+占位+真源两路 | `WorkshopBrowsePage.xaml:147-158`；`WorkshopBrowseItem.cs:24-25`（HasPreview）、`:91`（SampleData null）；`CommunityWorkshopBrowseSource.cs:186`；`StoreSearchWorkshopBrowseSource.cs:155`；`WorkshopBrowseEntry.cs:8` |
| 三通道原始规格 | `visual_system_2.0.md` §2.3 line 284（验收 line 288；行规格 line 277-283） |
| ModListItem 零宿主 | `ModListItem.xaml:38-40`；wave2b R2 节（全 App grep 零使用点） |
| PCL2 MyImage 事实（**行号实补**） | `PCL2_ref\Plain Craft Launcher 2\Controls\MyImage.vb`：7 天 TTL=:10；EnableCache=true=:15-24；Source 属性=:31-46；FallbackSource=:51-59；LoadingSource/NoIcon=:64-72；后台读盘=:88-89；稳定哈希缓存路径=:115；TTL 命中不刷新=:117-119；加载中图=:121；后台线程双源下载+回退=:123-153（BelowNormal 优先级=:153）；无淡入=全文零 Opacity |
| PCL2 事实二手整理 | `gui_pcl2_ref.md` §1.4（无淡入）；§1.3（无骨架/错误态在 MyPageRight） |
| 三通道+缓存全零实现 | wave2b：grep `GeometryConverter`/`ImageCache`/`PreviewCache` 零命中 |
| App 层无 CDN 优选 | `gui.md` §5.5（steam-net shared.akamai 弯路嫌疑） |
| R13 零消费 | `gui.md` §5.4 债#3（SwdmCard 硬编码 CornerRadius 5） |
| IA 契约/新闻复用 | `gui.md` §6.1（架构契约 1-4）、§6.2（70-80% 照抄+封面 C6） |
| M7/M8 耦合 | `gui_pcl2_ref.md` A3 M7、M8 |
| R12 图标现状 | `SphereHomePage.xaml:44-45`；VM 104-110（CDN header.jpg）；wave2b R12 偏差 1/2（位置/尺寸） |
| 动画常量落点 | `Ui/Themes/Common.xaml:28-49`（单一事实源）；`StaggeredEntrance` 25ms/400ms 封顶 |
| M4/M5 缓动类 | `Ui/Controls/SwdmOutBackEase.cs` 等（gui 域波次 1；状态见波次报告） |
| 两稿合并依据 | A 稿=本文件被覆盖前版本（docs/design/thumb_3channel_spec.md 2026-10-09）；B 稿=`takeover_2.1/gui_r02_spec.md`；合并评估=`wave_2.1/gr02_merge_review.md` |
