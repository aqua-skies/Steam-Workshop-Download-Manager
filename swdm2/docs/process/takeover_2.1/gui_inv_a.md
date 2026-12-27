# SWDM 2.x GUI 盘点报告 · 子域：页面与导航（归档 · 原文保真）

- **产出**：gui 域 wave1 A 专员（030d535f-4a4c-4577-ac23-b6fb344cb388），2026-10-08 ~23:05 交付并正式结算
- **方式**：只读盘点，未改任何文件、零 git 写操作、零 UI 自动化
- **归档**：gui-lead 转存，原文保真未改写（含交付精简版与完整版两稿合并）；引用入口=`takeover_2.1/gui.md` §1/§2/§4/§5/§6.2/§8

---

# SWDM 2.x GUI 盘点报告 · 子域：页面与导航（只读，未改任何文件）

范围：Ui/Pages/**、Views/**、Chrome/**、Navigation/** + UiTests 的 Transition/ZZChrome/ZZNavigation。实际目录结构与任务描述一致（Ui/Pages 存在）；测试三族实际位于 `tests/Swdm2.UiTests/Tests/{Transition,ZZChrome,ZZNavigation}/`（多一层 `Tests/`，相应调整路径）。全程序零修改、零 git 写操作。

## 1. 页面与视图清单

基类 `Ui/Pages/PageBase.cs`（抽象 UserControl，State 状态机 Empty/Loading/Content/Exiting；RunEnter/RunExit/StopAnimations 动画钩子）。其下 9 个可导航页（4 Pages + 5 Views） + 3 个弹窗（Window，不进导航栈）。

| # | 路径（swdm2/src/Swdm2.App/） | 用途 | 导航入口（用户如何到达） | 主题令牌键（DynamicResource） | 自定义控件 | 入场/过场动画 |
|---|---|---|---|---|---|---|
| P1 | Ui/Pages/SphereHomePage.xaml(.cs) | 球体主页（默认首页） | 启动即首页（MainWindow.xaml.cs:25 `Initialize<SphereHomePage>`）；导航条「主页」钮(MainShell_Nav_HomeButton) | swdm-SurfaceCanvasBrush, swdm-SurfaceCardBrush, swdm-StrokeCardBrush, swdm-TextPrimary/TertiaryBrush, swdm-SurfaceRaisedBrush, swdm-TextOnAccentBrush, swdm-Accent500Brush, swdm-SphereScrim(Common.xaml:63) | HomeSphereControl(Ui/Controls/HomeSphere，另一专员域) | **页面特有**：贴图点击→PageTransitionOrchestrator 前进四相(TextFade=LeftTabStrip_Inner / TabDrawer=LeftTabStrip / MainArea=SphereHostControl / DetailEnter=真实 GameSelectPage)→450ms 后 SwapDirect 无动画挂树(xaml.cs:52-74)；Loaded 启动球体动画；PageBase 默认 RunEnter/RunExit |
| P2 | Ui/Pages/WorkshopBrowsePage.xaml(.cs) | 工坊浏览（真源=社区HTML） | 导航条「浏览工坊」钮(MainShell_Nav_BrowseButton) | swdm-BoolToVisibility(页面级注册 xaml:17)、swdm-InverseBoolToVisibility、Text 3 级、Warning100/500、Danger100/500、SurfaceCanvas/Card/CardHover、Accent500、TextOnAccent | SmoothScrollAttach(挂 ListBox 内滚）, VirtualizingStackPanel(Recycling+Pixel) | PageBase 默认（Navigate 时 110→30ms 交错进入） |
| P3 | Ui/Pages/Download/DownloadPage.xaml(.cs) | 下载页 D5.7 IDM 体感完整版 | **无任何导航入口**（见 §8 技术债 D-01） | 仅 swdm-TextSecondaryBrush 一处；行级按钮全部未设主题画刷 | ctrl:Hint(三档通知） | 无特有；PageBase 默认 |
| P4 | Ui/Pages/Settings/SettingsPage.xaml(.cs) | 设置页（账号/SteamCMD/默认游戏/网络/外观/更新/高级） | 导航条「设置」钮；主页空态文本「无默认游戏，前往设置」(EmptyHint_Click, xaml.cs:77) | swdm-SurfaceCanvas/Card/Raised/Input, StrokeCard/StrokeInput, Text 3 级, Accent500, TextOnAccent, Warning 系列（无显式） | SmartScreenHintCard, DrawerSlide(A2 抽屉 300ms, xaml.cs:32-36) | DrawerSlide SlideDown/Up + PageBase 默认 |
| V1 | Views/GameSelectPage.xaml(.cs) | 游戏选择（联想搜索） | 导航条「选择游戏」钮；P1 贴图编排目标页；P1「下载 mod」钮；P2 顶栏「切换」钮(switchGame) | Text 3 级、Accent500、TextOnAccent | —（原生 ListBox/TextBox) | PageBase 默认；P1 编排 DetailEnter 相目标 |
| V2 | Views/ModDetailPage.xaml(.cs) | Mod 详情（API→社区回退→评论+冲突） | P2 条目「详情」钮(NavigateToModDetail(id))；导航条「Mod 详情（示例）」钮；游戏选择确认后回跳 | Danger100/500、Warning100/500、Text3级、Accent500/TextOnAccent、SurfaceBrush、DividerBrush | — | PageBase 默认；**粘性底部下载栏** Grid.Row=1(xaml:159-168, 84ea955 交付） |
| V3 | Views/DownloadsPage.xaml(.cs) | 下载列表骨架（D3.5b，注释自称"IDM row deferred to D5.7") | 导航条「⬇ 下载」钮(NavigateDownloadsCommand→**此页**)；ModDetail 下载入队后 NavigateToDownloads；P2 下载钮 navigateToDownloads | **零主题令牌**（见 §4 风险 b) | — | PageBase 默认 |
| V4 | Views/LibraryPage.xaml(.cs) | Mod 库+更新检查 | 导航条「Mod 库」钮 | Text3级、Accent500/TextOnAccent、WarningBrush + StaticResource swdm-BoolToVisibility(依赖 App.xaml) | — | PageBase 默认 |
| V5 | Views/DownloadCompleteDialog.xaml(.cs) | 下载完成弹窗（Window) | 下载链完成时弹出（调用点在 VM/Downloads 域） | 零主题令牌 | — | 无 |
| V6 | Views/ProxyConfigDialog.xaml(.cs) | 代理配置弹窗（Window) | 状态栏「配置代理」钮(StatusBar_ProxyConfigure→ConnectivityBarViewModel) | Text 3 级、Danger500、Accent500/TextOnAccent | — | 无 |
| V7 | Views/SteamGuardDialog.xaml(.cs) | Steam Guard 收码弹窗（Window, 模态） | 登录链（WpfSteamGuardPrompter) | 零主题令牌 | — | 无 |

（注：`Views/` 命名空间=`Swdm2.App.Views`；P1-P4 命名空间=`Swdm2.App.Ui.Pages[.Download/.Settings]`。)

## 2. Chrome 清单

- **路线**（D5.3 实证裁决，弃 WPF-UI FluentWindow/TitleBar)：`WindowStyle=None` + `AllowsTransparency=False` + 声明式 `WindowChrome`（MainWindow.xaml:32-36):CaptionHeight=48、ResizeBorderThickness=8(PCL2 Resizer 同值）、CornerRadius=6、GlassFrameThickness=0、UseAeroCaptionButtons=False。保留 DWM 阴影/Aero Snap。
- **自绘标题栏**(MainWindow.xaml:45-96):48px Grid，LinearGradientBrush(swdm-Accent400Color→Transparent)；BtnLogo(28×28, id=Main_Window_Logo, Path 星形）;BtnClose(28×28, id=Main_Window_Close, X 几何）与 BtnMin(id=Main_Window_Minimize, 横线几何），均 `WindowChrome.IsHitTestVisibleInChrome="True"` + `chrome:TitleButtonHover.Enable="True"`(xaml:71,86)。code-behind(MainWindow.xaml.cs:31-33):BtnClose→Close()、BtnMin→Minimized。
- **TitleButtonHover**(Ui/Chrome/TitleButtonHover.cs,A5):附加属性 Enable，hover scale 1→1.1 / 150ms QuinticEase，离开复原。**归属歧义**：`Ui/Chrome/` 不在开列的两条专员路径内——记录归属歧义，理由：它是 Chrome 动画件但物理位于 Ui/ 下；本报告仅为理解 Chrome 机制读取，不重复盘点。
- **CustomChromeFallback**(Chrome/CustomChromeFallback.cs):WM_NCHITTEST fallback 条款（边 8px/角 13px/caption 48px）。**全库零调用**（grep 实证：仅定义与 MainWindow.xaml:26、CustomChromeFallback.cs 内注释引用）——有意保留的死代码（fallback 条款，默认不挂）。
- 状态栏（MainWindow.xaml:150-205，窗口装饰边界）：三端点芯片+代理模式+「配置代理」+「↻ 刷新」。

## 3. Navigation 机制

- **PageNavigationService**(Navigation/PageNavigationService.cs,148 行）单实例（AppHost.cs:40/55/108 创建，`AppHost.Navigation` 全局静态）：
  - 容器替换：`ContentControl PageHost`(MainWindow.xaml:142) `.Content` 直接换页，不用 Frame/Page。
  - 返回栈：`Stack<Func<PageBase>>` 工厂快照（push 时求值防可变 `_current` 闭包 bug）。
  - `Navigate<T>`:重入保护（_navigating 吞连点）→从宿主 `FindResource("swdm-MotionPageOut/In")` 取 Duration 令牌驱动时序：StopAnimations → RunExit → +pageOut 替换 Content(新页 Opacity=0) → +pageIn 抬升 Opacity=1 + RunEnter → `CommandManager.InvalidateRequerySuggested()`(死钮修复点，t62)。
  - `GoBack`:出栈 → PushContentDirect(无时序）+ InvalidateRequerySuggested。`SwapDirect`(t65):无动画挂树+入栈（编排接管路径）。`Initialize`:首页直接放置。
  - 时序推进=DispatcherTimer(Render 优先级）;headless 驱动不跑 Dispatcher 帧（PageNavigationTests 注释自证）→计时器不 tick。
- **页面注册表**：无集中注册表；工厂闭包散布于 MainShellViewModel(ViewModels/MainShellViewModel.cs:151-255):8 个 Navigate* RelayCommand + NavigateToDownloads/NavigateToModDetail(无参/带 id)。
- **导航可达性（代码实证，grep Navigate<T> 全集）**：
  - 默认首页 SphereHome；导航条全局按钮：返回/主页/下载/浏览工坊/选择游戏/Mod库/Mod详情（示例）/设置——8 键，任何页面可见。
  - 页面内出口：SphereHome→GameSelect（贴图/下载mod/空态→Settings);GameSelect→ModDetail（确认）;WorkshopBrowse→ModDetail（条目详情，带真实 PublishedFileId)/GameSelect（切换）/Downloads（条目下载）;ModDetail→Downloads（入队后）。
  - **Ui/Pages/Download/DownloadPage 零入口**（所有 Navigate<DownloadsPage> 均指 Views/DownloadsPage)——孤立页。
  - LibraryPage 无页内出口（仅导航条+GoBack)。
  - 3 个 Dialog 为 Window 弹窗，不进页面栈。
- **过场动画体系**：①PageBase.RunEnter/RunExit 交错进入（stagger 25/15ms、fade 100ms、双段位移 250/350ms OutBack、退出 70ms);②PageTransitionOrchestrator(Navigation/PageTransitionOrchestrator.cs,命名空间 Swdm2.App.Ui.Navigation——与文件夹 Navigation/ 不一致，见 §8 D-05)四相状态机（ForwardExiting/ForwardEntering/HomeReturning/HomeSettling)+时间线（Phase TextFade/TabDrawer/MainYield/DetailEnter;DetailProfile 200/200/150/250 重叠 0/100/0/0;SphereProfile 250/200/200 起点值**未接线**=参数待重标定）;③唯一编排消费者=SphereHomePage.OnGameTileClicked(xaml.cs:52-74)，失败降级直接导航。

## 4. 主题消费现状（页面层）

- 主流良好：P1/P2/P4/V1/V2/V4/V6 颜色一律 DynamicResource swdm-*（各页注释自标 t2 §1.4 不变量③）。P1 历史 #14000000 已于 2.0.2 令牌化为 swdm-SphereScrim(xaml:69 注释为证）。
- 风险现象（只报现象，守护测试 NoHardcodedColorTests 归另一专员）：
  a) **Views/DownloadsPage.xaml 零主题令牌**：按钮 Pause/Resume/Retry/Cancel 与全部 TextBlock 无 Foreground/Background 绑定→主题切换时继承系统默认色=主题盲页（且按钮文案全英文，与其余页中文统一矛盾，违反 t62 中文整改精神）。
  b) **DownloadCompleteDialog / SteamGuardDialog 零主题令牌**（纯系统默认窗体外观）。
  c) **StaticResource 转换器依赖 App.xaml**:LibraryPage.xaml:33/59/103 与 ModDetailPage.xaml:53 用 `{StaticResource swdm-BoolToVisibility}`，键仅注册于 App.xaml:18；WorkshopBrowsePage.xaml:16-19 有页面级回退注册（D9.1 注释明言为 XamlReader 无 App 上下文防崩），后两页无→脱离 App 上下文（驱动/设计器）解析即失败（与 §6 环境门同族）。
  d) **导航层与主题耦合**：PageNavigationService 用 `_host.FindResource("swdm-MotionPageOut/In")`、PageBase 用 `FindResource(swdm-Motion*)` 共 8 个 Duration/Easing 令牌——宿主未合并 Common.xaml 时抛 ResourceReferenceNotFoundException；TransitionWiringTests:28-31 须显式在 host.Resources 合并 Common.xaml 才能跑，产品里靠 App.xaml 全局合并。
  e) 页面 XAML 未发现硬编码 #RRGGBB 颜色（grep 仅有 swdm-SphereScrim 的历史注释）。

## 5. 与交接报告（HANDOVER_NEXT_AI.md）逐条核对

一致项：
1. §A4 `Ui/Pages/`:SphereHomePage/WorkshopBrowsePage/Download/DownloadPage/Settings/SettingsPage/PageBase — **一致**（文件全在）。
2. §A4 `Views/`:GameSelectPage/ModDetailPage/DownloadsPage/LibraryPage/三 Dialog — **一致**(7 组 XAML+cs 全在）。
3. §A4 `Navigation/`:PageNavigationService（三处 InvalidateRequerySuggested=死钮修复点）— **一致（语义）**:代码两处字面调用（:89 Navigate 进入计时器尾、:124 PushContentDirect)覆盖三路径（Navigate/GoBack/Initialize+SwapDirect)，报告「三处」与现状语义一致。
4. §A4 PageTransitionOrchestrator「PCL2 式过场」+ §B4 三测试族存在 — **一致**（TransitionWiringTests/ChromeCompositionTests/PageNavigationTests 文件在 `Tests/` 子层）。
5. §5 bdaa9c8「SettingsPage 只读 UpdateDownloadProgress 两向→APPCRASH,改 OneWay」— **一致**：现码 SettingsPage.xaml:190 `Mode=OneWay`。
6. §5 84ea955「ModDetailPage 粘性底部下载栏」— **一致**：xaml:157-168 Grid Row=1 固定栏。
7. §5 t67「StartGame 死钮→steam://run/{appid}」— **一致**：MainShellViewModel.cs:187 `steam://run/{g.AppId}` + catch 静默。
8. §9/§0.5 SP-3 驱动模式与重定向纪律 — **一致**（UiTestsDriver Program.cs 自述同族）。
9. §A4 主题「Light.xaml 薄荷清晨默认 + ThemeService DynamicResource 全局换」— **一致**：App.xaml:13-15 Common/Accent/Light 合并。

差异项：
1. **过场交换时长 130ms vs 110ms**：报告 §A4 原文「PageTransitionOrchestrator(PCL2 式过场 **130ms 交换**+30ms 进入）」vs 代码现状：令牌 `swdm-MotionPageOut=0:0:0.11`(Common.xaml:36)=**110ms**、`swdm-MotionPageIn=30ms`(Common.xaml:37)，且 ChromeCompositionTests:145-146 断言 110/30，PageNavigationService.cs:15 注释亦写「PCL2 实测 110→30ms」。结论：报告数字（130ms)失真，实际 110ms。
2. **Chrome 实现描述误导**：报告 §A4 原文「`Chrome/`+`Ui/Chrome/`:自绘标题栏 **CustomChromeFallback+TitleButtonHover**」vs 代码现状：CustomChromeFallback 是**零调用的 fallback 死代码**（MainWindow.xaml:26 注释「默认不挂」），实际 chrome=WindowChrome 声明式命中区+MainWindow 自绘标题栏+TitleButtonHover 挂载。结论：把死代码与活代码并列描述，误导读者以为 CustomChromeFallback 在用。
3. **页面归属与命名空间不一致（报告未提）**:PageTransitionOrchestrator 文件在 `Navigation/` 但命名空间 `Swdm2.App.Ui.Navigation`（文件夹/命名空间断裂）;Views/DownloadsPage(Ui 之外的 Views)与 Ui/Pages/Download/DownloadPage 并存且前者为活页后者为孤立页（报告 §A4 把两者并列罗列未指出入口差异）。
4. **handover §C 人员表 visual-20 域「App/Ui(Themes/Controls/Pages/HomeSphere)、Views、动画件、布局」** vs 本次任务把 Views/ 与 Chrome/Navigation/ 拆给我——无冲突，仅记录 Views 双清单重叠（两边都列 Views，本次以任务开列为准）。
5. **§B4「ZZNavigation/PageNavigationTests（死钮修复回归）」**:文件在 `Tests/ZZNavigation/`(多一层 Tests/ 目录）——路径微差，已调整。

## 6. ZZChrome / ZZNavigation 驱动内 XamlParse 环境门（静态采集，未复现）

- **报错内容（handover §9 记录）**:ZZChrome/ZZNavigation/Feature 三族=UiTestsDriver 进程内 `XamlParseException`(TitleButtonHover 解析）=A/B 实证预存（stash 版本号改动前后同失败），产品实机正常（2.0.2 桌面启动存活 Responding=True）。定位=**非阻塞可选排查**。
- **触发条件（静态）**：反射执行器 UiTestsDriver(Program.cs)在同一 STA 进程顺序实例化全部测试类；ChromeCompositionTests 构造 `new Application()`(裸应用，无 App.xaml)+手工合并 Common/Accent/Dark（**不含 Light**），再 `XamlReader.Parse` 剥 x:Class/Click 的 MainWindow.xaml（内含 `chrome:TitleButtonHover.Enable="True"`,xaml:71/86);PageNavigationTests 同裸 Application 构造后 `new ModDetailPage()`（BAML 内 `StaticResource swdm-BoolToVisibility`/Light 主题画刷需 App.xaml 上下文）。
- **驱动 vs 产品代码环境差异（静态实证）**：
  1. 产品=编译期 BAML+App.xaml 全局资源（Common/Accent/Light+两转换器 swdm-BoolToVisibility/Inverse)+完整 Application 生命周期；驱动=裸 `new Application()`+手工三字典（缺 Light.xaml、缺 App.xaml:18-20 的两个转换器键）→ModDetailPage/LibraryPage 的 StaticResource 加载时解析即可能失败。
  2. ZZChrome 的 XamlReader.Parse 是**未编译 XAML 运行时解析**（对附加属性 TitleButtonHover.Enable 的类型解析依赖调用方程序集上下文），与产品的 BAML 编译期解析路径不同。
  3. 驱动 STA 线程不跑 Dispatcher 帧（Program.cs:13-14 自注「需要 Dispatcher 回 UI 线程的测试会失败」、PageNavigationTests 注释「DispatcherTimer 不 tick」）→时序类断言在驱动内不可达。
  4. 单进程跑全量测试类→共享 Application.Current/静态状态交叉污染（产品单实例无此问题）。
- 结论：三族失败与驱动环境（裸 Application+缺 Light/转换器+无 Dispatcher 帧+XamlReader vs BAML）吻合，非产品缺陷；未来白天可用 `dotnet run --project tests/UiTestsDriver -- <类型前缀>` 定向复验（驱动支持类型过滤，Program.cs:72-75)。本轮未复现、未修复（遵命）。

## 7. 健康度

- **构建**：`cmd /c "cd /d <swdm2> && dotnet build Swdm2.sln -warnaserror"` → **已成功生成，0 警告 0 错误**（增量 Debug,11 个项目 DLL 全产出，用时 1.78s；输出存 `gui_a_build.txt`)。注：任务给定的双引号原形式在本机 PS 包裹的 bash 下嵌套引号被解析破坏、输出文件根本不生成（exit 1);改用单引号包裹的等价 cmd 命令成功（命令内容与给定口径一致：cd /d swdm2 + dotnet build Swdm2.sln -warnaserror + 直重定向 txt)。
- **逻辑类 UI 测试**：**跳过并注明**。理由：①handover §0.5 给出的口径是整跑 `dotnet run --project tests/UiTestsDriver`(「UI 逻辑域」），未给出排除 FlaUI/UIA 的逻辑子集聚合口径，而驱动会反射执行整个 UiTests 程序集（含 E2E/Sweep 等夜间禁止族）；②我范围的三族正是 §6 环境门记录的已知驱动内失败族，复现代价高且被定为非阻塞可选排查；③夜间无交互桌面。建议：白天交互桌面用驱动类型前缀过滤定向跑 Transition/ZZChrome/ZZNavigation，或 qa 域补出逻辑子集白名单口径。

## 8. 遗留问题与技术债（页面/导航/Chrome/过场子域）

- **D-01 孤立页 Ui/Pages/Download/DownloadPage**(Ui/Pages/Download/DownloadPage.xaml):全库零 `Navigate<DownloadPage>` 引用（grep 实证）——D5.7 完整版下载页悬挂在 Pages 树内但无入口；导航条/VM 均绑 Views/DownloadsPage(D3.5b 骨架）。证据：_tmp_nav.txt 仅 MainShellViewModel:158/237 指向 Views/DownloadsPage。两页功能高度重叠（行模板 AutomationId 相同前缀 DownloadsPage_TaskList_Item_*),后者零主题令牌。
- **D-02 主题盲页 Views/DownloadsPage**(Views/DownloadsPage.xaml):零 DynamicResource 主题令牌+英文按钮文案（与其余页中文统一矛盾，t62 中文整改未覆盖到）。
- **D-03 弹窗零主题**：DownloadCompleteDialog、SteamGuardDialog 未接主题令牌（换肤后外观不变）。
- **D-04 StaticResource 转换器硬依赖 App.xaml**:LibraryPage.xaml:33/59/103、ModDetailPage.xaml:53 缺页面级回退注册（对照 WorkshopBrowsePage.xaml:16-19 有），与驱动 XamlParse 环境门同根。
- **D-05 命名空间/文件夹断裂**：PageTransitionOrchestrator 位于 `Navigation/` 但命名空间 `Swdm2.App.Ui.Navigation`（与 PageNavigationService 的 `Swdm2.App.Navigation` 混存）。
- **D-06 CustomChromeFallback 死代码**(Chrome/CustomChromeFallback.cs):有意保留的 fallback 条款，零调用；MainWindow.xaml:26 注释自证「默认不挂」。建议保留但handover描述需修正（见 §5 差异 2）。
- **D-07 ModDetailPage 重复评论 ListBox**(ModDetailPage.xaml:151-153):`ModDetailPage_Comments`(无模板、同绑 Comments)与 `ModDetailPage_CommentList_Items`(130-149 模板化）重复，前者为死元素/残留。
- **D-08 SphereProfile 过场剖面未接线**(PageTransitionOrchestrator.cs:191):球体退场剖面仍是 §2.8.4 起点值且注释自标「参数待重标定/终值待 t54 落地后对齐」——与交接 §5 t71 球体取景已交付相比，退场编排侧未收口。PageNavigationService/PageBase 全部时序参数同样是「PCL2 实测起点值」注释标注待重标定（经验复验纪律要求交付前实测锁定）。
- **D-09 导航层资源耦合**：PageNavigationService/PageBase FindResource(swdm-Motion*)对宿主资源上下文的硬依赖（§4 d)，测试需显式合并 Common.xaml。
- **D-10 导航条静态标签**「Mod 详情（示例）」常驻导航条（MainShell_Nav_ModDetailButton，Content="Mod 详情（示例）")——示例/demo 入口进生产导航，与用户「非必要不添加按键/死按键禁止交付」纪律的边界值得讨论组复核（该钮功能真实：进入示例详情页）。

## 9. 2.1 复用性观察（游戏新闻模块=新闻列表页+新闻详情阅读页+收藏）

可直接复用：
- **页面骨架**：WorkshopBrowsePage 是新闻列表页最佳模板——ListBox+VSP 虚拟化+SmoothScrollAttach 平滑滚动+搜索/筛选/分页栏+示例/错误双横幅（IsSampleData/HasError)+空态占位封面槽位（HasPreview)+条目级双动作钮（详情/下载）+页面级转换器注册防驱动崩（xaml:16-19）。约 70-80% 可照抄。新闻详情页复用 ModDetailPage 骨架（ScrollViewer 长文+来源标注+粘性底部操作栏可改「收藏/打开原文」)。
- **导航接入点（最自然位置）**：`MainShellViewModel` 加 `NavigateNewsCommand`（8 个 Navigate* 之一，工厂闭包模式一致）+ MainWindow.xaml 导航条 StackPanel(xaml:105-140) 加一个 `MainShell_Nav_NewsButton`(契约 id 命名规范现成 `MainShell_Nav_*`）。成本≈1 个 RelayCommand+1 个 Button+1 个 NewsPage+NewsDetailPage(编排 SwapDirect 或 Navigate 均可）。与 2.1「游戏为中心 IA 重构」（新闻=游戏主页下级分区）兼容：未来 IA 重构时该钮可下沉到游戏分区 tabs，PageNavigationService 单例+GameId 参数化无需结构改造（与 research-lead 的 Prism 同构结论一致）。
- **过场动画**：贴图/列表→详情的自然路径=PageTransitionOrchestrator 前进四相（SphereHomePage.OnGameTileClicked 是现成接线范例：StartForward(TransitionTargets 四相）→450ms→SwapDirect，失败降级直接 Navigate）；新闻详情进入可整样复用。
- **收藏机制**：DefaultGameService(默认游戏绑定/持久化）是全局收藏集合的现成模式（Load/Save+即时响应）。
- **VM 契约**：Browse VM 的加载状态机+错误映射+防抖/在途取消可直接映射到新闻列表（ISteamNews 匿名源，appid 同键）。
- 注意：新增页若用 StaticResource 转换器，务必照 WorkshopBrowsePage 模式做页面级注册（避 D-04 环境门族）；颜色一律 swdm-*（避 D-02)。

---

附：健康度证据文件 gui_a_build.txt（0 警告 0 错误）；本报告全部结论均有 file:line 证据，见各节。
