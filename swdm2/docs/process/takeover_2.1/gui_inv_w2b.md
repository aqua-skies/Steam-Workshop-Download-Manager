# wave2b 代码定点审计报告（R3/R4/R2/R12/R16）— 归档原文保真

- **产出**：gui 域 wave2b 代码定点审计专员（b13e94f7-5945-4ced-b993-04a3efcab25d），2026-10-08 ~23:5x 交付
- **方式**：只读，零修改；范围 swdm2/src/Swdm2.App/{Ui,Views,Navigation,Chrome}+对照 swdm2/docs/visual_system_2.0.md
- **归档**：gui-lead 转存原文保真；引用入口=`takeover_2.1/gui.md` §4 矩阵 v0.6（R2/R4/R12/R16 行依据）

---

# wave2b 代码定点审计报告（R3/R4/R2/R12/R16）— 只读，零修改
范围：swdm2/src/Swdm2.App/{Ui,Views,Navigation,Chrome} + 对照 docs/visual_system_2.0.md。以下路径均相对项目根。本报告修正 wave2a 若干初判（见每条"对矩阵的修正"）。

## R3（标题不加"mod"冗余前缀）— 结论：已实现
- ModListItem.xaml:43-46 主标题 `TitleText Text={Binding Title, ElementName=ItemRoot}`（DP：ModListItem.xaml.cs:20）；副标题 47-51。
- WorkshopBrowsePage.xaml:161-164 条目标题 `Text={Binding Title}`，注释 160 明确"标题=mod 名字优先（无 Mod #xxx 前缀）"。
- 示例数据 WorkshopBrowseItem.cs:63-95 SampleData：namePool=纯 mod 名（"遗忘之城"等 21 个 + 后缀"Ⅱ"/"·重制版"），**无任何 mod/Mod 前缀**；注释 59-61 记录 D9.1(t67) 整改用户骂点"假数据 Mod #123456·剧情作品"。
- 真源路径 WorkshopBrowseItem.cs:44-52 FromEntries：Title=e.Title 原样传递，不加前缀。
- grep "Mod #"/"sample" 在 App 层 VM/Pages 零残留。"Mod 详情"/"Mod 库"为导航按钮功能名，非条目标题，不违反 R3。
- 与 visual_system_2.0.md §2.3（272-287）主/副标题层级一致，无偏差。
- 对矩阵的修正：wave2a 初判"已实现"→ 补齐 file:line 证据，判定不变。

## R4（默认排序 UI）— 结论：部分（逻辑层完整，排序选择器是空壳）
- WorkshopBrowsePage.xaml:81-83 `SortCombo` ComboBox（id=WorkshopBrowsePage_SortCombo，SelectedIndex={Binding SortKeyAsIndex, TwoWay}）；84-85 `SortDescCheck`"降序"CheckBox（{Binding SortDescending}）。
- **关键缺陷：SortCombo 下拉项从未填充**——XAML 无 ComboBoxItem、无 ItemsSource（对照 97-104 PageSizeCombo 有 4 项）；WorkshopBrowsePage.xaml.cs 全 79 行无 SortCombo 引用；全 App+tests grep "SortCombo" 仅命中 XAML 声明（81-82）与注释（27）。运行时=空下拉框，用户无法切换排序键；仅"降序"复选框与"重置"钮可用。
- VM WorkshopBrowsePageViewModel.cs：默认排序已实现=SortKey=UpdatedAt(54)、SortDescending=true(61)；SortKeyAsIndex 桥 77-86（0=Title/1=Subscribers/2=UpdatedAt）；排序执行 399-408；重置回 UpdatedAt desc 307-308。BrowseSortKey 三键枚举 WorkshopBrowseItem.cs:101-106。
- visual_system_2.0.md grep "排序/SortKey/默认排序" 零命中 → R4 无视觉规格基线，需求源仅为 R1-R16 用户指令。
- 缺口：给 SortCombo 补 3 个 ComboBoxItem（标题/订阅数/更新时间）或绑 ItemsSource；默认排序逻辑本身无需改。
- 对矩阵的修正：wave2a 初判"R4 默认排序完全证据空白"→ 现在有实证：默认排序（更新时间降序）逻辑与默认值已实现，缺陷仅在用户可操作的排序选择器为空壳。建议矩阵 R4=部分，证据=this 节。

## R2（条目缩略图）— 结论：部分（槽位+网络图通道接通；三通道/缓存规格未实现）
- WorkshopBrowsePage.xaml:147-158 缩略图槽位：48×48 Grid；`Image Source={Binding PreviewImageUrl}`(149)；无图=Border 占位"暂无封面"(151-157，text.tertiary)。
- HasPreview：WorkshopBrowseItem.cs:24-25（null/空=占位）。
- 真源两路填充 PreviewImageUrl：CommunityWorkshopBrowseSource.cs:186（item.PreviewUrl 社区 HTML 解析）、StoreSearchWorkshopBrowseSource.cs:155（i.TinyImage）→ 生产路径有真实网络图（WorkshopBrowseEntry.cs:8 注释=tiny_image 方形贴图裁剪源）。
- SampleData PreviewImageUrl=null（WorkshopBrowseItem.cs:91，诚实占位）。
- 差距 vs §2.3 line 283 图标三通道（SVG path 矢量 GeometryConverter / 本地位图 / 网络图 7 天缓存+占位+Fallback）：App 层 grep GeometryConverter/ImageCache/PreviewCache 全零命中；ModListItem.xaml:38-40 的 IconPresenter（"三通道，宿主页注入"）**无任何宿主页面**——ModListItem 全 App 层零使用点（仅 obj 生成文件引用）；WorkshopBrowsePage 走内联 DataTemplate 不用 ModListItem；网络图仅 WPF Image 原生行为，无 7 天缓存、无失败 Fallback 组件。
- 附带死亡组件问题：ModListItem（含 §2.3 的 42px 行/勾选竖条/悬停浮层全套）无宿主=从未在真实页面出现，违反"非必要不添加/添加必须有效"纪律；其 §2.3 验收判据（287）无法完成。
- 对矩阵的修正：wave2a 初判"部分（槽位契约在位渲染证据缺）"→ 精化：槽位契约+网络通道+真源填充在位；未实现的是三通道中的 SVG/位图通道与 7 天缓存/Fallback，以及 ModListItem 图标注入链整体（零宿主）。

## R12（默认游戏卡）— 结论：已实现（四槽位+空态全在，命令链有效），但与 §2.9 有 6 处规格偏差
位置=SphereHomePage.xaml 内嵌左列 LeftTabStrip（无独立 DefaultGameCard 控件文件；"独立卡"形态=独立 Border，26-28，符合 §2.9"与导航选项卡分开的独立卡"）。
- i 名：TitleText 36-39 = {Binding DefaultGameTitle}（VM SphereHomePageViewModel.cs:29-33；空=UpdateDefaultGame 91 显示"未绑定默认游戏"）。
- ii 图标：IconImage 44-45 = {Binding DefaultGameIcon}；VM 104-110 拼 Steam CDN header 图（cdn.cloudflare.steamstatic.com/steam/apps/{id}/header.jpg，1.x 实证可用）。
  **偏差1 位置**：规格 §2.9 line 446"图标在 i 名上方 8px"，实装 Grid Row0=名/Row1=图标=图标在名**下方**（VM 注释 35 自称"图标（上）"与 XAML 布局自相矛盾）。
  **偏差2 尺寸**：规格 48×48，实装 64×64（41）。
- iii 开始：StartButton 54-58 Content="开始游戏"（规格文案"开始"=偏差3）；Command=StartGameCommand → steam://run/{appid} 真协议（MainShellViewModel.cs:181-194，失败静默不崩）；未绑定 CanExecute 禁用（VM 70-72，D9.1 死钮整改）。
  **偏差4**：§2.9/§2.10 hover scale 1.1/150ms 该钮无触发器证据。
- iv 下载 mod：DownloadModButton 59-63 Content="下载 mod" → GameSelectPage（MainShellViewModel.cs:195-197）。
  **偏差5**：规格=link.default 次级链接钮+点击"该游戏联想预填"，实装=普通 Button 且导航不传游戏参数=无联想预填；契约 id 规格 DefaultGameCard_DownloadModLink vs 实装 _DownloadModButton。
- 空态：EmptyHint 47-51"无默认游戏，前往设置"text.tertiary 灰字 ✓（规格 449）；点击→设置页（SphereHomePage.xaml.cs:77-84）。
  **偏差6**：规格"整卡可点跳设置"，实装仅提示字 TextBlock 可点（Cursor=Hand 与"不点亮不引导点击"裁定略有张力）。
- 疑点（需截图复核）：EmptyHint 与图标 Border 同处 Grid.Row=1，Z-order 后者叠于前者之上=空态文案压在 64×64 图标占位框内。
- 契约 id：A7 `<视图>_<控件>_<语义>` 结构合规，但三个后缀与规格不一致（_TitleText vs _Title、_IconImage vs _Icon、_EmptyHint vs _Empty），_DownloadModButton vs _DownloadModLink。
- 对矩阵的修正：wave2a 初判"已实现"→ 功能层面维持"已实现"，但附 6 处 §2.9 偏差+1 处叠放疑点；gui.md 若做逐字对照建议标"已实现（规格偏差 6）"。

## R16 辅助（D-10 复核）— 结论：部分（示例入口仍在生产导航条）
- MainWindow.xaml:132-135：Button id=MainShell_Nav_ModDetailButton，**Content="Mod 详情（示例）"**（文案确认带"示例"），Command={Binding NavigateModDetailCommand}。
- 命令链可达且有效：MainShellViewModel.cs:154-156 → AppHost.Navigation.Navigate<ModDetailPage>（真实页面+真实 VM，导航不带 id → 详情内容取决于 VM 上次加载状态）。
- **示例入口在生产导航条内**：与"主页/下载/浏览工坊/选择游戏/Mod 库/设置"同级同排（MainWindow.xaml:105-140 同一 StackPanel）。
- 对照冲突：visual_system_2.0.md line 394 裁决"原『示例 mod 详情页』降为次级页面"+ §2.8.4 line 435"选项卡=下载/库/设置"——示例页虽降次级，但其顶级导航钮（且保留"（示例）"文案）仍在主导航条 = gap：移除该钮，或改为不带"示例"文案的次级入口。
- 附带：MainShellViewModel.cs:28 类注释仍写"两页导航（ModDetailButton/DownloadsButton）"=历史遗留注释与现状 7 钮不符。
- 对矩阵的修正：wave2a 初判"部分"维持，本节补齐文案与排布的 file:line 实证；R16 截图 fallback 条款（gui.md）不受影响（本节为纯代码证据）。

## 汇总
已实现=R3；部分=R4（空排序选择器）、R2（三通道+缓存未实现/ModListItem 零宿主）、R12（功能在、§2.9 偏差 6）、R16（示例钮在生产导航条）。
最高优先补齐：① SortCombo 三选项（R4，一行 XAML 级缺陷但用户完全无法切换排序）；② R16 示例钮移除/降级；③ R12 图标位置尺寸回归 §2.9；④ R2 三通道与缓存或裁剪 §2.3 规格。

（记忆：本轮审计结论已记入今日日志 memory_log，kind=fact。）
