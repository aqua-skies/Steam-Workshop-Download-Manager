# SWDM 2.1 UI 设计研究报告（归档 · 原文保真）

- **产出**：gui 域 wave1 C 专员（a48cfb66-c2ea-4f10-9f16-2807a527a0d7），2026-10-08 22:50 交付
- **归档**：gui-lead 转存，原文保真未改写；引用入口=`takeover_2.1/gui.md` §8
- **任务来源**：captain 22:0x 广播 C 项（WPF 侧"网络常见 UI 设计方案与技巧"研究，配合用户"足够舒适的 UI 交互"要求）

---

# SWDM 2.1 UI 设计研究报告：网络常见 UI 模式 × 本项目映射
（UI 设计研究专员 · 纯研究零修改 · 2026-10-08 22:50）

## 0. 研究范围与检索状态诚实声明

**读取的对照基准（全部完整阅读）**：
- `docs/design/design_tokens.md`（令牌定义层，1.x QSS 谱系但数值被 2.0 继承）
- `docs/design/visual_language_study.md`（PCL2 源码实读视觉语言研究）
- `swdm2/docs/visual_system_2.0.md` v1.4（**WPF 落地层对照基准**：薄荷清晨 21 令牌 + WCAG 实算 + SwdmCard/ModListItem/Hint/球体主页/DefaultGameCard/动画清单 A1-A6 全规格）
- `swdm2/docs/design_baseline_2.0.md`（9+1 条锁定决策）
- `docs/HANDOVER_NEXT_AI.md`（D 节 PCL2 对标要点）

**检索实况（按设计对照纪律如实标注）**：
- bing 引擎全部 0 结果（降级 exa）；tavily 可用且质量高；perplexity 未配置。
- `web_fetch` 三篇关键页（aiuxdesign 置信度模式 / NN/g 空态 / eleken snackbar）**全部 30s 超时**——本机夜间网络降级，与内容无关；本报告对这些源**以搜索快照内容为据并标注"仅快照级验证"**，未误读为内容不存在。
- 末两轮检索（Steam 折扣页设计、新闻阅读态排版）**超时未获取**，相关条目标"未获取到"并退用"模型知识·未联网验证"标注。
- **凡未获 URL 实证的模式均显式标注"模型知识·未联网验证"，不与检索到的模式混同。**

---

## 1. 可迁移清单总表

### A. 游戏中心 / launcher 类（游戏上下文壳与分区导航）

| # | 模式名 | 来源 | 简述 | 可迁移性 | 三原则评估 | 与现有令牌/控件对接点 |
|---|---|---|---|---|---|---|
| A1 | 游戏上下文壳（顶栏/侧栏切换当前游戏） | [lanspread launcher 重设计](https://git.comff.net/ddidderr/lanspread/commit/6415a4e517b7b42b420ac66050ad4b6d7b760ccb?files=design%2Flauncher)（Steam 风格+封面+状态编码动作+游戏详情覆盖层）；[GameIndex](https://github.com/atxoxx/GameIndex)（跨商店统一启动器+库管理）；模型知识补充：Steam/Playnite 通用模式 | 以当前游戏为上下文中心，其它分区皆属于该游戏 | **需改造**：侧栏 §2.6（180px/56px 折叠）、顶栏快切（t67 已有）、球体贴图点击跳 GameSelectPage（2.8.3 已定）三件已就绪；新增的是"分区全部感知当前游戏" | 精简✓（不新增导航层级，复用 MainShell_Nav）/ 体感✓（切换=主页球体或快切一次操作）/ 功能✓ | MainShell_Nav_*、SphereHome_GameIcon_\<appId\>、DefaultGameCard、GameSelectPage |
| A2 | 游戏详情覆盖层 | 同上 lanspread | 点击游戏卡弹出详情覆盖层而非整页跳转 | **不推荐 2.1 首版**：与已定 PageNavigationService 返回栈+粘性下载栏架构重复，多一层覆盖层增加状态机复杂度；先走整页 | 精简✗（多一层机制）/ 体感△ / 功能可省 | —（若后议：mod 详情页已有覆盖层需求可再评估） |
| A3 | 状态编码动作按钮（按状态显示"运行/安装/更新"） | lanspread + 模型知识（Steam 库同款） | 按钮文案/颜色随对象状态变化 | **需改造**：DefaultGameCard_StartButton 已复用 steam://run/{appid}；新闻/价格分区无游戏状态概念，此模式仅限库/下载行 | 精简✓ / 体感✓（状态即按钮，零阅读成本）/ 功能✓ | DownloadTaskRowViewModel 状态机（Pending/…/Completed） |
| A4 | 空态 = 指引文案 + 主操作（不默认全空白） | [NN/g 空态设计 3 准则](https://www.nngroup.com/articles/empty-state-interface-design)（仅快照级验证）；[Setproduct 空态](https://www.setproduct.com/blog/empty-state-ui-design)；[ui-skills 空态集](https://www.ui-skills.com/collections/empty-state-design) | 空屏必须说明"这里是什么、下一步做什么"，不允许真空 | **直接复用**：SphereHome_EmptyHint 已是同款（"在设置里绑定游戏后，图标会浮上球体"）；新闻/价格/收藏空态照抄此模式 | 精简✓（文案即组件）/ 体感✓（消除"是卡了还是没数据"疑惑）/ 功能✓ | PageState.Empty（状态机 §2.5）、Hint 控件、text.secondary 居中 |
| A5 | 错误态：具体原因 + 人话 + 何时恢复 + 重试 | [Agriculture Design System 状态模式](https://design-system.agriculture.gov.au/patterns/loading-error-empty-states)；[LogRocket 状态最佳实践](https://blog.logrocket.com/ui-design-best-practices-loading-error-empty-state-react) | 错误信息具体化、去术语、给恢复路径 | **直接复用**：Hint(Error 档 danger.500) + 真实异常文本替换（visual_system §2.5 已引 PCL2 MyLoading 同款）；**必须复用 EnrichDetailAsync 已落地的"双失败合并 ErrorMessage"诚实口径** | 精简✓（复用现有 Hint）/ 体感✓ / 功能✓ | Hint、PageState.Exiting→Error 扩展、ConnectivityBar 三端点探测诚实横幅 |
| A6 | 加载态：骨架屏匹配被替换内容形状、能不用 spinner 就不用 | [ui-skills 空态集](https://www.ui-skills.com/collections/empty-state)（"Match loading skeletons to the content they replace, skip spinners when possible"）；LogRocket 同上 | 骨架屏形状=内容形状，降低感知延迟 | **需改造**：WPF 无现成骨架组件；新闻列表用 ModListItem 42px 行轮廓+shimmer（DoubleAnimation 重复）；价格卡用 SwdmCard 轮廓。Loading 组件保留百分比文本（PCL2 式） | 精简△（新增一个骨架控件）/ 体感✓✓（比 spinner 舒适）/ 功能✓ | StaggeredEntrance（25ms 交错总 400ms）、ModListItem 行高 42、SwdmCard 折叠态 40px（天然骨架尺寸） |
| A7 | 弱化文本保留足够对比度 | [ui-skills 空态集](https://www.ui-skills.com/collections/empty-state)（"muted text 需足够对比度保持易读"） | 次级文字不能靠"看起来淡" | **直接复用**：现有 text.tertiary #646E78=4.96:1、dark #6E8579=4.67:1 已达标，无需动 | 精简✓（零改动验证即可）/ 体感✓ / 功能✓ | text.tertiary 令牌（WCAG 实算表 visual_system §1.2） |
| A8 | 键盘焦点环可见 | [ui-skills 空态集](https://www.ui-skills.com/collections/empty-state)（:focus-visible、44px 触摸目标） | 键盘用户必须看见焦点位置 | **需改造**：WPF 无 :focus-visible；用 FocusVisualStyle（虚线矩形 stroke.focus=accent.deep #15835A）+ Tab 导航链；触摸目标 44px≈按钮 42px 行高已近 | 精简✓（样式层）/ 体感✓（键盘可达性=R16 按钮扫描的天然伙伴）/ 功能✓ | stroke.focus=accent.deep、ModListItem 42px 行、A7 AutomationId 载体 |
| A9 | 中心化主题令牌系统 | [Omikuji launcher QML 前端](https://deepwiki.com/omikuji-launcher/omikuji/9-qml-frontend-and-ui-system)（central shell 编排全局状态 + Theme 令牌 + 自绘组件库） | 启动器类应用普遍自建令牌层而非用库主题 | **直接复用（已落地）**：Light/Dark/Accent/Common 四字典 + ThemeService 是同构实现，保持即可 | 精简✓ / 体感✓ / 功能✓ | Ui/Themes/*、ThemeService、DynamicResource 全树 |

### B. 价格展示类

| # | 模式名 | 来源 | 简述 | 可迁移性 | 三原则评估 | 对接点 |
|---|---|---|---|---|---|---|
| B1 | 现价大字 + 划线原价 + 折扣百分比 | [shadcn 价格历史组件](https://www.shadcn.io/blocks/storefront-price-history)（current price + 90 日高/低 + 趋势）；[ITAD 价格史页](https://isthereanydeal.com/game/price/history/)；[ITAD 使用指南（Steam 社区）](https://steamcommunity.com/sharedfiles/filedetails/?id=2860007324) | 三件套：现价、被划掉的原价、折扣胶囊 | **直接复用**：现价 title_lg 18/600 + 原价划线 text.tertiary + 折扣胶囊 radius.pill | 精简✓（一行三件套信息完整）/ 体感✓（比价心智零学习）/ 功能✓（现价/史低/价格变化三字段全覆盖） | text.title_lg、text.tertiary+TextDecorations.Strikethrough、radius.pill、success.500 |
| B2 | 史低提示徽章（含"新史低"区分） | [ITAD 字段惯例](https://isthereanydeal.com/game/price/history/)（flag: H=史低/N=新史低/S=店低，见并行研究记录）+ shadcn trend indicators | 史低≠店低，徽章区分等级 | **需改造**：ITAD obj.deal.flag 已给语义，UI 映射三徽章（全网史低/店低/新史低）；颜色禁用"红涨绿跌"股票直觉（中国用户红涨），改用语义色：**降价/史低=success.500（优惠=正面），涨价=text.secondary 中性或 warning**，此裁决须进 DEV_PLAN | 精简✓ / 体感✓（语义一致避免误读）/ 功能✓ | success.500、warning.500、surface.selected 胶囊底 |
| B3 | 价格历史迷你时间线 | [shadcn price history](https://www.shadcn.io/blocks/storefront-price-history)（90 日趋势 timeline）；[Decky price history 插件](https://github.com/draftdev-plex/deckdeals)（Steam 商店页内嵌价格史） | 内嵌小折线图展示历史走势 | **需改造/建议 2.1 次要迭代**：点数小可自绘 Path+Polyline（零依赖、可像素断言）；LiveCharts2 备选但增重。首版可只给"史低数值+日期"文字，图表后议 | 精简✓（首版不上图表）/ 体感△（图表是加分项非必需）/ 功能△ | 自绘 Path（SVG path 模式 §2.7）、stroke.hairline 坐标轴 |
| B4 | 多渠道比价表（店名+价格+链接） | [ReUI 比价块](https://reui.io/blocks/ecommerce/comparison/comparison-1)、[shadcn comparison list](https://www.shadcn-ui-blocks.com/blocks/ecommerce/product-list/comparison-list)、[The Comparator 界面指南](https://thecomparator.tech/academy/buyers/interface-guide/) | 横向/纵向比价表，含徽章与 sticky 标签 | **需改造**：ITAD games/overview 给 shop 列表；WPF 侧用 DataGrid 或卡片列；每行"店名→外链（steam:// 或浏览器）"。**注意外链按钮每页面必须真实有效（R16/按键纪律），无结果店不渲染行而非渲染死链** | 精简△ / 体感✓ / 功能✓ | link.default、radius.sm 行、stroke.hairline 分隔 |
| B5 | 来源徽章（来源店/来源渠道标注） | [The Comparator](https://thecomparator.tech/academy/buyers/interface-guide/)（value score badges）；比价站通用店 logo | 每个价格旁标来源 | **直接复用（诚实标注的载体）**：ITAD 渠道显式徽章 `IsThereAnyDeal`、LLM 渠道徽章 `AI 检索`（详见第 2 节） | 精简✓ / 体感✓ / 功能✓✓（诚实标注强制项的 UI 形态） | surface.selected 底+stroke.card 描边+radius.xs 3px+link.default 文字（logo 无资源时文字徽章） |
| B6 | 时效标注（"更新于 X"相对时间） | [ITAD 指南](https://steamcommunity.com/sharedfiles/filedetails/?id=2860007324)（average deal/total 概念）；模型知识补充：金融/比价站通用"as of" | 价格是时点数据，必须标时间戳 | **直接复用**：`更新于 3 小时前` text.tertiary 11px；**>24h 自动灰化+刷新按钮**（按钮有效：点击真刷新，按键纪律） | 精简✓ / 体感✓（知情决定可信度）/ 功能✓ | text.tertiary、text.disabled 灰化、刷新钮 stroke.input |
| B7 | 置信度分类标签优于裸百分比 | [AlterSquare 不确定 AI 输出设计](https://altersquare.io/blog/designing-interfaces-around-uncertain-ai-outputs)（High/Medium/Uncertain 分类标签+红绿灯）；[AI Design Patterns 置信度可视化](https://www.aiuxdesign.guide/patterns/confidence-visualization)（仅快照级验证：不等价呈现所有 AI 输出）；[arXiv 2402.07632](https://arxiv.org/html/2402.07632v4)（显示不确定性帮助用户认识错误边界、形成适当信任） | 用 3 档分类标签而非 87% 这类伪精确数字 | **直接复用（LLM 渠道核心机制）**：ITAD=实证（高）/ LLM 结构化命中（中）/ LLM 自由文本（低=不确定）。**禁止把百分比置信度呈现为"87% 正确"——会制造伪精确信任** | 精简✓✓（三档标签比百分比更少认知成本）/ 体感✓ / 功能✓✓（幻觉防御） | warning.500 色点+text.secondary 标签文案、Hint(Warning 档) |
| B8 | 降价提醒/愿望单 | [shadcn price history alerts](https://www.shadcn.io/blocks/storefront-price-history)；[dealRadar](https://github.com/rj9884/dealradar)（本地优先价格追踪+降价告警） | 价格跌破阈值时通知 | **不推荐 2.1 首版**：需后台轮询/通知通道，与 ITAD 礼貌间隔（500 请求/5min ToS）耦合；标"2.2 议题"。需要愿望单收藏可先复用新闻收藏机制 | 精简✗（新通道）/ 体感△ / 功能可缺 | —（未来：本地通知 toast=Hint 或系统通知） |
| B9 | 涨跌箭头与颜色编码 | shadcn trend indicators（部分印证）+"模型知识·未联网验证"（金融惯例本身） | ▲▼+颜色表达方向 | **需改造+需讨论组裁决**：文化直觉冲突（中国股市红涨绿跌 vs Steam 折扣绿优惠）。**建议：降价↓=success、涨价↑=warning、无变化=neutral**，并在首次使用处给一句话图例提示（一次即可，避免唠叨）。此项属"参数类经验"，按复验纪律须在小范围用户处确认直觉后再锁 | 精简✓ / 体感✓（有图例零误读）/ 功能✓ | success.500/warning.500/text.secondary + Path 箭头几何（§2.7 图标库） |

### C. 新闻 / 内容流类

| # | 模式名 | 来源 | 简述 | 可迁移性 | 三原则评估 | 对接点 |
|---|---|---|---|---|---|---|
| C1 | 卡片五层信息层级（锚点→标题→支撑文→元数据→单一主操作） | [AL Design Group 卡片最佳实践](https://www.alfdesigngroup.com/post/best-practices-to-design-ui-cards-for-your-website)（视觉锚点=缩略图；标题=主信息；短支撑行；元数据"在挣得位置处"出现；一个主操作；次操作视觉安静） | 一张卡只做一件事的层级纪律 | **直接复用**：新闻卡=封面锚点→标题→摘要两行→来源+时间元信息行→收藏星标（次操作，悬停淡入同 ModListItem 右侧按钮组机制） | 精简✓✓（元数据"挣得位置"= 不堆砌）/ 体感✓（扫读路径清晰）/ 功能✓ | SwdmCard、缩略图 radius.xs、cardTitle 13/600、cardMeta 11 secondary |
| C2 | 字号层级（大标题/中副标题/小正文） | [Webflow 卡片视觉层级](https://webflow.com/blog/ui-design-cards)（标题 18-24 粗、副标题 14-16 中、正文 10-12 小） | 三档字号建立层级 | **需改造**：项目谱系 10-22 已覆盖（title 15/title_lg 18）；**新闻标题建议用 title 15/600（列表）与 title_lg 18（详情）**，不引入 24（hero 保留给空态大标题），保持谱系窄而一致 | 精简✓（不加新档位）/ 体感✓ / 功能✓ | swdm-TextTitle/TitleLg/Hero |
| C3 | 收藏交互：次操作视觉安静+悬停淡入 | AL Design Group（"secondary actions stay visually quiet"，见 C1 同源）+ PCL2 MyListItem 右侧 25×25 图标钮悬停才淡入（visual_system §2.3 已定） | 收藏不抢主操作注意力 | **直接复用（机制已在 ModListItem 落地）**：星标 Path 图标绑 DynamicResource（选中=warning.500 明黄），点击即时反馈 ≤150ms（A9 约束）+ motion.spring 300ms 回弹强调 | 精简✓ / 体感✓✓（低密度默认按需展开）/ 功能✓ | ModListItem 悬停按钮组机制、warning.500（明黄=收藏语义，PCL2 星标同族直觉）、motion.spring |
| C4 | 加载更多 > 无限滚动 | [NN/g 无限滚动贴士](https://www.nngroup.com/articles/infinite-scrolling-tips)（无普适最优解）；[SaaS UI 分页模式](https://www.saasui.design/blog/saas-pagination-infinite-scroll-ux-patterns)（无限滚动适合开放式发现流）；[Crocoblock](https://crocoblock.com/blog/pagination-vs-infinite-scroll)（发现流用无限滚动，其余分页/加载更多）；[Yuliana Z. 大规模研究](https://medium.com/@yulianaz/infinite-scrolling-pagination-or-load-more-buttons-e20b1f4d42ed)（最优=加载更多+懒加载混合，首屏 10-30 条） | 有界内容流不用无限滚动 | **需改造（采"加载更多"）**：Steam 新闻=有界+日期分组，**无限滚动破坏页脚可达性+VSP 回收测量**（与 §3 不变量冲突）；用"加载更多"按钮+VirtualizingStackPanel Recycling（已定路线 A）+首屏 20 条 | 精简✓（一个按钮+已有虚拟化）/ 体感✓（可控节奏、保留页脚与"到底了"感知）/ 功能✓ | VSP 路线 A 全套属性、Button swdm 样式、StaggeredEntrance 用于新批次 |
| C5 | 骨架屏（列表与封面占位） | ui-skills（同 A6）+ LogRocket（状态组件可复用） | 加载期用内容形状占位 | **需改造**：WPF 自绘 shimmer；新闻封面占位=SurfaceCard 底+圆形/矩形轮廓（PCL2 MyImage LoadingSource 占位同族思想，图标三通道已有 fallback 先例） | 精简△ / 体感✓✓ / 功能✓ | SwdmCard 轮廓、Loading 组件百分比文本（保留） |
| C6 | 图片懒加载+占位+Fallback | visual_language_study §2.3（项目已引 PCL2 MyImage：7 天缓存+FallbackSource+LoadingSource）；网络图 CDN 实测在 HANDOVER §6 | 图标三通道机制 | **直接复用（机制已定）**：新闻封面同理——CDN 优先 shared.akamai（实测 282ms）、占位+fallback，失败不崩溃 | 精简✓ / 体感✓ / 功能✓ | 图标三通道（SVG path/位图/网络）、AsyncCache 300s 类似缓存策略 |
| C7 | 列表交错进入动画 | 已定 A1（25ms stagger 总 400ms 单行 200ms QuinticEase）= 本项目自研模式，与 [developerux 微交互原则](https://developerux.com/2025/04/11/7-principles-of-interactive-animation-in-ux)（动画为状态变化预告）同源 | 列表逐行凝实 | **直接复用（已落地）**：新闻列表接入 StaggeredEntrance；**加载更多新批次只动画新批次**（命名轨道防重入，AniHelper 同键停旧） | 精简✓ / 体感✓✓ / 功能✓ | StaggeredEntrance、AniHelper 命名轨道 |
| C8 | 阅读态排版（行宽/行高/对比） | **未获取到**（专项检索超时）→ 退用"模型知识·未联网验证"：正文行宽约 45-75 字符、行高 1.5-1.6、左对齐 | 长文阅读舒适度 | **需改造+需复验**：text.body 12 行高 1.5 已在区间内；新闻**详情正文建议临时升一档到 13px**（阅读场景，谱系内已有 TitleSm 字号但行高放宽）——此项属观感参数，按经验复验纪律须 D5.x 实测标定后锁，不提前锁死 | 精简✓（不引入新令牌，复用谱系）/ 体感✓ / 功能✓ | text.body/TitleSm、TextOptions.TextFormattingMode=Display（A4） |
| C9 | 收藏是全局集合而非游戏分区子集 | 模型知识·未联网验证（产品 IA 判断，非检索所得） | 收藏跨游戏存在 | **需改造+需讨论组裁决**：与 DEV_PLAN"不做多游戏横向比较"有张力。**建议：新闻收藏=全局库的一个标签视图，收藏条目自带来源游戏标签**（复用库分类机制），避免收藏被困在分区里变死数据 | 精简✓（复用库分类）/ 体感✓ / 功能✓ | LibraryPage 分类机制、DownloadTaskRow 游戏副标题模式（任务行同样带游戏名） |

### D. 通用舒适交互

| # | 模式名 | 来源 | 简述 | 可迁移性 | 三原则评估 | 对接点 |
|---|---|---|---|---|---|---|
| D1 | 动画时长四档区间 | [ui-skills 交互设计时长表](https://www.ui-skills.com/skills/wshobson/interaction-design)（100-150ms 微反馈/200-300ms 过渡/300ms+ 大位移）；[SmoothUI 动画最佳实践](https://smoothui.dev/docs/guides/animation-best-practices)（微交互 100-200/标准 200-300/页面 300-400/装饰≤1000）；[Colorado DCS 动效令牌](https://dcs.colorado.gov/ids/digital-guidelines/design-tokens/motion-interaction)（复杂≤800ms、微交互最小 100ms、>500ms 需理由）；[NN/g 动画时长](https://www.nngroup.com/articles/animation-duration)（modal 200-300ms、位移越长越需平滑）；[developerux](https://developerux.com/2025/04/11/7-principles-of-interactive-animation-in-ux)（150-250ms） | 微反馈快、过渡中、页面慢 | **直接复用（已对齐）**：项目 90/150/200/250/300 谱系**完全落在国际通用区间**（90ms 略快于 100ms 下限但=PCL2 实测同款，已有先例可保）。**建议补两条上限令牌**：复杂/装饰动画≤800-1000ms、>500ms 必须有明确理由（写入 Common.xaml，零感觉开销） | 精简✓（补令牌不加机制）/ 体感✓✓ / 功能✓ | swdm-MotionColor/Fast/Base/Slow/Spring；新增 swdm-MotionMax（800ms） |
| D2 | 反馈四职能（确认/定位/注意/连续） | [ui-skills 交互设计](https://www.ui-skills.com/skills/wshobson/interaction-design)（Feedback=确认动作发生；Orientation=来源去向；Focus=引导注意；Continuity=过渡保持上下文） | 评审语言：每个动画回答这四问 | **直接复用为设计评审准则**（DEV_PLAN 验收判据话术，零实现成本） | 精简✓✓ / 体感✓ / 功能✓ | 用于 A1-A6 动画清单逐条自问 |
| D3 | 动画偏好（减少动态用户） | [NN/g 动画时长](https://www.nngroup.com/articles/animation-duration)（对动态敏感用户需平滑无突兀） | 尊重 reduced-motion 偏好 | **需改造→建议 2.1 不做**：WPF 无系统级 reduced-motion 查询（需 Windows API 读 SystemParameters）。作为"弯路嫌疑-低优先"记录，2.2 讨论组再议；**当前缓解=时长谱系本身保守+无闪烁切换门已有** | 精简✗（机制重）/ 体感△（少数用户）/ 功能可缺 | （未来：SystemParameters 高对比度联动 ThemeService） |
| D4 | Snackbar/Toast 定位：可能被错过=太微妙 | [Eleken Snackbar UI 最佳实践](https://www.eleken.co/blog-posts/snackbar-ui)（仅快照级验证：用户可能错过消息则 snackbar 太弱；不可逆破坏性操作不能用 snackbar，需更强机制） | 轻反馈与强反馈分级 | **直接复用**：项目无 snackbar 组件→**下载完成=Hint 或系统通知**；**破坏性确认（清库/删游戏）用 Dialog（z4+真实阴影）**；轻量的"已收藏"=就地星标状态变化（不要 toast，状态即反馈——与"非必要不添加"同源） | 精简✓✓（不引入 toast 组件）/ 体感✓ / 功能✓ | Hint 四档、DownloadCompleteDialog、z4 DropShadowEffect |
| D5 | 错误与警告六场景 | [设计模式汇总（Medium）](https://medium.com/design-bootcamp/errors-and-warnings-ux-design-patterns-6f4d791202b5)（支付失败须用户选下一步/永久删除/会话过期/**带着未保存更改离开屏幕**/破坏性确认） | 危险操作的反馈设计清单 | **需改造（第 4 场景直接对应 §4 风险）**：切换游戏时若新闻详情有未保存阅读态/价格模块在途请求→**不是 dialog 拦截，而是在途取消+状态机清理**（见第 4 节 R1/R6）；永久删除才用 dialog | 精简✓ / 体感✓（少弹窗少打断）/ 功能✓ | PageState 状态机、Dialog、Hint |
| D6 | 状态组件可复用化 | [LogRocket 状态最佳实践](https://blog.logrocket.com/ui-design-best-practices-loading-error-empty-state-react)（把 loading/error/empty 做成可复用组件，与主表分离） | 状态不是每页各写 | **直接复用（已部分落地）**：PageState {Empty, Loading, Content, Exiting} 状态机+Loading 组件已有；**新闻/价格页直接接入 PageBase 状态机**，三者共用一套状态视图（骨架 Hint 空态） | 精简✓✓ / 体感✓（一致的状态体验）/ 功能✓ | PageBase.RunEnter/RunExit、PageState |
| D7 | "每样东西都要有用途" | [uxdesign.cc loaders&empty states](https://uxdesign.cc/when-to-use-loaders-empty-states-ebd23cecc7d6)（Marie Kondo 式：只留需要的东西，每样要有用途） | 克制原则 | **直接复用为评审准则**：与用户"非必要不添加按键、死按键禁止交付"纪律**同源**，是 R16 全面按钮扫描的设计侧法理依据 | 精简✓✓ / 体感✓ / 功能✓ | R16 按钮扫描方法论 |
| D8 | 图标+文字双覆盖导航项 | 模型知识·未联网验证（launcher 通用），侧栏已定 | 图标配文字降低误点 | **直接复用（已落地）**：侧栏 180/56px 折叠态即图标条 | 精简✓ / 体感✓ / 功能✓ | 侧栏 §2.6 |

---

## 2. 价格模块 UI 诚实标注设计建议（来源徽章 + 时效 + 置信度）

**设计原则（一句话）**：LLM 幻觉不得与 ITAD 实证数据同权重呈现；视觉权重=证据强度；用户一眼能区分"这是商店事实"与"这是 AI 猜测"。

### 2.1 三级置信度呈现阶梯（视觉降级核心）

| 级 | 触发条件 | 呈现样式 | 令牌 |
|---|---|---|---|
| **实证** | ITAD API 直接返回（现价/史低/店低） | 正常卡片：现价大字 title_lg 18/600 + 划线原价 + 折扣胶囊 + 来源徽章 `IsThereAnyDeal` | surface.card、text.primary、success.500 |
| **中** | LLM 给出但结构化可交叉验证（字段齐、店铺在 ITAD 已知店表内） | 次级卡片：中字号 title 15 + **warning 描边** + 徽章 `AI 检索·待核验`（warning 色点+文字） | stroke.input→warning.500 描边、text.secondary |
| **低（不确定）** | LLM 自由文本、无来源或验证失败 | **纯文本行**：text.secondary + 数字前加"约"字 + 虚线下划线，Tooltip 声明"AI 生成内容，未经核实，请以商店页面为准"；**禁止给史低徽章/折扣胶囊** | text.secondary、TextDecorations 破折线、Hint(Info) |

关键：**低置信度数据绝不与实证数据并排同字号混显**。渠道分区呈现：上半区"商店价格（ITAD）"、下半区"参考价格（AI 检索）"，两区视觉权重明确分层（卡片 vs 文本块）。

### 2.2 来源徽章规格

```
[徽章] = surface.selected 底 + stroke.card 1px + radius.xs 3px + 文字 11px
  · ITAD 渠道：文字 link.default #15835A，内容 "IsThereAnyDeal"
  · LLM 渠道：文字 warning.500 #E5A300，内容 "AI 检索"
  · 徽章可点击→展开来源详情（时间/原始查询/渠道说明），点击必须真实有效
```

### 2.3 时效标注规格

- 每个价格右侧：`更新于 3 小时前` text.tertiary 11px（相对时间，绝对时间在 Tooltip）。
- **超时降级**：数据龄 >24h → 整块 text.disabled 灰化 + 刷新按钮（按钮必须真触发重取，按键纪律；与在途取消令牌联动）。
- ITAD 与 LLM 渠道**各自独立标注时效**（LLM 的"更新时间"= 检索时间，不是价格时间，须区分文案："检索于 X" vs "更新于 X"）。

### 2.4 措辞纪律（幻觉防御的文案层）

- 禁止："史低 ¥29"、"当前售价"等确定语气用于 LLM 数据。
- 强制："约 ¥29""参考价格""AI 检索为…""请以商店页面为准"。
- LLM 未命中时：显式空态"未获取到价格信息"+一句话原因（网络/无此游戏/店无该区）+重试按钮（有效）。**禁止静默显示 0 或空白假装有数据**（同 EnrichDetailAsync 字段诚实标注先例，HANDOVER §A2）。

### 2.5 涨跌标记

降价：success.500 + ↓ 箭头 + "降至史低"胶囊（若 ITAD flag=N）；涨价：warning.500 + ↑；无变化：text.secondary "价格持平"。**红涨绿跌直觉冲突项须讨论组裁决**（B9），首次出现处给一行图例。

---

## 3. 新闻模块信息层级建议（标题/来源/时间/摘要/封面）

### 3.1 列表卡（SwdmCard 变体）

```
┌──────────────────────────────────────────┐
│ [封面 16:9·radius.lg 8·占位骨架]    [☆]  │  ← 锚点（懒加载+fallback）；星标=右上角悬停淡入
│ 标题（title 15/600，单行 CharacterEllipsis）│  ← 主信息
│ 摘要（body 12，MaxLines=2 截断，secondary） │  ← 支撑文（两行封顶，不换行炸版）
│ 来源名(link.default 11) · 3 小时前(tertiary)│  ← 元数据行（各"挣得位置"）
└──────────────────────────────────────────┘
```

层级依据：AL Design Group 卡片准则（锚点→标题→支撑文→元数据→单一主操作；次操作视觉安静）。收藏星标=次操作（warning.500 明黄选中态，点击 motion.spring 300ms 回弹）。

### 3.2 详情阅读态

返回箭头+来源页名（PageBase 返回栈已有，15px）→ 标题 title_lg 18/700 → 元信息行（来源·时间·作者）→ 封面大图 → 正文（建议 13px+行高 1.5-1.6，**参数待重标定** C8）→ 底部固定收藏/返回操作栏（复用 ModDetail 粘性底部栏模式 84ea955——同样是"内容流+主操作"结构，**按钮在阅读态全程有效**）。

### 3.3 加载与分页

- 首屏 20 条 + 日期分组标题（今日/昨日/本周，section 16px padding）+ **"加载更多"按钮**（不采用无限滚动，NN/g+VSP 双重理由 C4）。
- 状态机：加载中=骨架（42px 行轮廓+封面轮廓）；空=指引文案（"暂无该游戏新闻，换一款游戏或稍后再试"）；错误=具体原因+重试（A5/A6 同款）。
- 进入动画：StaggeredEntrance 25ms 交错（C7），加载更多批次只动新批次。

---

## 4. 游戏上下文壳交互风险清单（切换当前游戏时）

| # | 风险点 | 说明与建议防线 |
|---|---|---|
| R1 | **未保存的阅读/输入态丢失** | 新闻详情滚动位置、搜索框输入文本属于"当前游戏分区上下文"。建议：切换=顶层导航事件，分区页状态随分区销毁（与返回栈策略 R2 联动）；输入态若要保留须显式设计（如搜索词随游戏保存），不可隐式遗忘也不可隐式带到新游戏 |
| R2 | **返回栈"幽灵上下文"** | PageNavigationService 返回栈 `Stack<Func<PageBase>>` 若混入游戏分区页：切游戏后按"返回"会回到**旧游戏**分区页，数据却是新游戏或过期→灾难。建议：**切换当前游戏=清空游戏分区栈、保留全局区（下载/库/设置）栈**，或双栈结构（全局栈+游戏栈，切换=重置游戏栈）。此项属核心导航契约，须进 DEV_PLAN 架构契约 |
| R3 | **下载队列归属被误过滤** | 下载队列是全局（IDM 体感核心：一直可见）。切换游戏**不得过滤丢失任务行**；下载页提供"全部/当前游戏"筛选（默认全部）；**每个任务行带游戏名副标题**（ModListItem 双行信息层级天然位置） |
| R4 | **球体主页与默认游戏卡双真相** | DefaultGameService 即时响应（t64）已有；切游戏后球体贴图集合与左侧 DefaultGameCard 必须**由同一 CurrentGame 会话原语驱动**（DEV_PLAN"core 会话原语"），UI 各处单向订阅，禁止任何 UI 组件自持第二份当前游戏状态 |
| R5 | **分区页过期数据（最危险的隐蔽 bug）** | 切换游戏后工坊/新闻/价格页的缓存与列表若不失效→显示**前一款游戏**内容。建议：CurrentGame 变更=分区缓存失效事件（类比联想缓存 300s+在途取消机制），分区页进入时校验数据所属游戏 id，不符即重新加载并播 StaggeredEntrance |
| R6 | **在途请求写回旧上下文** | 价格/新闻加载中的请求若在切换后返回，其回调会更新已属于新游戏的视图。建议：迁移搜索联想的**在途取消令牌**（Interlocked 取消）机制到价格/新闻加载；回调前校验游戏 id |
| R7 | **收藏的全局性 vs 分区隔离** | 新闻收藏若是"当前游戏分区私有"，换游戏后看不到收藏=数据被藏起来。建议：收藏=全局集合+来源游戏标签（C9），库内可按游戏筛选 |
| R8 | **顶栏快切的硬切闪烁** | t67 顶栏快切游戏若直接替换分区内容=无过渡闪烁。建议：切换走 PageTransitionOrchestrator 110ms 退出+30ms 进入过场（已定），或分区内容级 StaggeredEntrance 刷新，**禁止硬切** |
| R9 | **无默认游戏时分区死链** | 未绑定游戏时，工坊/新闻/价格分区若给空列表或死按钮=违反按键有效性纪律（R16/用户硬约束）。建议：空态指引（A4 同款文案模式："在设置里绑定游戏后…")+整卡可点跳设置（DefaultGameCard 空态已为此立例）；**禁止渲染无效分区入口** |
| R10 | **全局区与游戏区共用返回栈混淆** | 设置页（全局）与工坊页（游戏分区）在同一栈中时，GoBack 语义不明。建议：栈项记录区域标记（global/game），GoBack 只回同区或按 R2 双栈方案 |
| R11 | **输入法/焦点态残留** | 切换时焦点在分区内搜索框→焦点应随分区销毁释放或归位到安全位置（避免新分区首键误触发搜索） |
| R12 | **会话原语的域归属** | CurrentGame 会话状态属 core/sysfeat（DEV_PLAN 已定），GUI 只读订阅；**GUI 层任何自设"当前游戏"变量=设计缺陷**（与 R4 同一根源，列入代码评审禁止项，可写 NoSecondCurrentGame 断言测试） |

---

## 5. 对照基线结论（按 design_baseline_2.0.md §五 协议）

**与基线一致**：
- 视觉令牌体系（§1.2 21 令牌+WCAG 实算）、90/150/200/250/300 动效谱系、侧栏导航、PageState 状态机、VSP 路线 A 虚拟化——与国际通用做法（ui-skills/SmoothUI/DCS/NN/g 时长区间、LogRocket 状态组件化、Yuliana 分页研究）**全部相容，无需推翻既有锁定决策**。
- 用户"非必要不添加按键/死按键禁止交付"纪律 ↔ uxdesign.cc"每样东西要有用途"：外部方法论佐证用户直觉，R16 扫描有据。

**与基线冲突/超出的发现（标注）**：
- **超出**：价格诚实标注的视觉降级阶梯（第 2 节）为 2.1 新区域，ITAD/LLM 双渠道无现成项目先例可抄，但 AI 置信度可视化（aiuxdesign/AlterSquare/arXiv）提供成熟框架。
- **超出**：涨跌颜色编码存在文化直觉冲突（红涨绿跌 vs 绿优惠），基线未涉及，须讨论组裁决（B9）。
- **冲突**：无——检索未发现任何要求推翻已锁定令牌/动画/虚拟化决策的证据。

**弯路嫌疑（可能因网络不稳误读）**：
- web_fetch 三篇关键页+末两轮检索全部超时=本机夜间网络降级，**不代表这些模式不存在或不可行**；白班网络好时建议对 aiuxdesign.guide 置信度模式页与 NN/g 空态原文做一次换源复验（fetch 原文），以及补检"Steam 折扣页设计"与"新闻阅读态排版"两个未获取主题。
- bing 全夜不可用、perplexity 未配置：报告引用以 exa/tavily 快照为主，标注齐全。

**采信/搁置/复验的决定**：
- **采信**：卡片五层层级（C1）、加载更多而非无限滚动（C4）、置信度三档标签（B7）、动效时长区间对齐结论（D1）、空/错态具体化（A4/A5）、错误反馈分级（D4/D5）。
- **搁置**：价格历史图表（B3，2.1 次要）、降价提醒（B8，2.2）、游戏详情覆盖层（A2）、reduced-motion（D3）。
- **复验**：阅读态字号 13px+行高（C8，D5.x 实测标定）、涨跌配色直觉（B9，小范围用户确认）、三篇关键页原文换源复验、两个未获取主题补检。

**一句话总结**：2.1 新增三模块（价格/新闻/游戏上下文壳）不需要新增设计语言——全部落在薄荷清晨令牌+SwdmCard/ModListItem/Hint/PageState/动画清单地基上；**真正的新工作是诚实标注的视觉降级阶梯、返回栈的区域语义（R2/R10）与缓存失效契约（R5/R6）**，这三处应作为 DEV_PLAN 的架构契约级条目而非 UI 微调处理。

（报告完。检索来源 URL 已在文中内联标注；未联网部分均已显式标注"模型知识·未联网验证"或"未获取到"。）
