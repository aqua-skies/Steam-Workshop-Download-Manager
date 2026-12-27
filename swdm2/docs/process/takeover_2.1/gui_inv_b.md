# SWDM 2.x GUI 构建域只读盘点报告 · 子域：控件/主题/HomeSphere/动画件 + 设计文档（归档 · 原文保真）

- **产出**：gui 域 wave1 B 专员（770df2e5-5b47-42b5-a5c3-caafadc4b54a），2026-10-08 23:05 交付
- **方式**：静态分析（未构建、未跑测试、未动任何文件）
- **归档**：gui-lead 转存，原文保真未改写；引用入口=`takeover_2.1/gui.md` §1/§2/§4/§5/§6.2/§8
- **注意**：报告中"文档对照"基准为 `swdm2/docs/visual_system_2.0.md` 等（`swdm2/docs/design/` 不存在；根目录 `docs/design/` 由 C 研究另行读过）

---

# SWDM 2.x GUI 构建域只读盘点报告 — 子域：控件/主题/HomeSphere/动画件 + 设计文档
盘点人：gui 域 B 号专员（控件/主题/动画） · 2026-10-08 23:05 · 方式：静态分析（未构建、未跑测试、未动任何文件）

## 0. 结构修正（任务书前提 vs 实际目录）
- **`swdm2/docs/design/` 不存在**；无 `design_tokens` / `visual_language_study` 文件。本子域设计真源实际为 `swdm2/docs/visual_system_2.0.md`（含令牌表/组件规格/动画清单 A1-A6/§5 PCL2 对照表）、`design_baseline_2.0.md`、`process/sphere_framing.md`、`process/contrast_real.md`。以下"文档对照"均指这些文件。
- **HomeSphere 实际路径 = `swdm2/src/Swdm2.App/Ui/Controls/HomeSphere/`**（任务书假定 `Ui/HomeSphere/` 不存在；交接 §A4 写的 `Ui/Controls/HomeSphere/` 是对的）。
- UiTests 测试在 `tests/Swdm2.UiTests/Tests/{Themes,Controls,Animation,HomeSphere,DeadButton}/`（比交接 B4 描述多一层 `Tests/`）。
- 本机 glob/grep 工具在此中文路径项目反复 30s 超时，全部改用 `cmd /c dir/findstr → 临时 txt`；read 工具遇 2 次 auto-review 502，重试成功。目录列表证实范围内无缺件文件。

## 1. 控件清单（Ui/Controls 12 件 + HomeSphere 5 件）
| 控件 | 路径 | 用途 | 关键 DP / 契约 | 动画行为 |
|---|---|---|---|---|
| SwdmCard | Ui/Controls/SwdmCard.xaml(.cs) | PCL2 MyCard 等效，三层结构 ShadowLayer/CardLayer/MainGrid；折叠卡 | Title(string)、IsExpanded(bool,默认 true) | 悬停 **90ms 四路并行**：标题色 TextPrimary→LinkDefault、箭头色、阴影 α 0.07→0.4、BlurRadius 6→14；点击切 IsExpanded（150ms 高度 + 250ms 箭头旋转 180°）；PlayExit 200ms scale 1→0.92+淡出；折叠高 40 |
| ModListItem | ModListItem.xaml(.cs) | PCL2 MyListItem 等效，行高 42，双行信息层级 | Title、Subtitle、IsSelected | 悬停 RectBack 浮层（scale 0.75→1，时长=MotionFast×1.6）+按钮组淡入；整行按下 0.98（90ms）；勾选竖条双段生长（40%/200ms QuadraticEase+60%/300ms BackEase）；收起 120ms+70ms；选中标题色→Accent400 200ms |
| Hint | Hint.xaml(.cs) | 语义提示条（左 3px 色条+圆角 2+padding 12,9） | Message、Kind(Info/Success/Warning/Error)、CloseAutomationId(<页面>_Hint_Close)、SemanticColor | 无动画（设计如此）；关闭钮→Collapsed |
| SmartScreenHintCard | SmartScreenHintCard.xaml(.cs) | D6.3 SmartScreen 未签名诚实引导卡 | 无（纯展示，契约 id SmartScreenHint_*） | 无 |
| SmoothScrollViewer | SmoothScrollViewer.cs | PCL2 MyScrollViewer 等效 | 含 ScrollViewerBehavior.VerticalOffset 附加 DP（Storyboard 动画偏移的桥） | 滚轮→300ms QuinticEase（读 swdm-MotionSmoothScroll/EaseOutExtraStrong） |
| SmoothScrollAttach | SmoothScrollAttach.cs | ListBox 附加属性，**不包 ScrollViewer**（A2 不变量④：虚拟化列表不被 ScrollViewer 包） | IsEnabled(附加) | 内部 scroller 挂 PreviewMouseWheel→300ms 平滑；WheelStep 0.4、兜底 300ms |
| AniHelper | AniHelper.cs | 命名轨道动画辅助（PCL2 AniStop 语义） | — | StartColor 用独立可写 brush 防 frozen 资源污染 + Completed 后 SetResourceReference 回 DynamicResource（**主题切换即时生效不丢绑**）；StartDouble/StopAll |
| AnimationFrameSampler | AnimationFrameSampler.cs | 帧采样门 | — | CompositionTarget.Rendering 计数；FrameWindow=60、MinFps=20、SampleUntilWindowOrTimeout(4000ms) |
| DrawerSlide | DrawerSlide.cs | A2 抽屉下拉 | — | 300ms QuinticEase，TranslateY −ActualHeight→0 + Opacity 0→1；SlideUp 反向；Completed 钉死终态 |
| Overshoot | Overshoot.cs | A4 过冲回弹 | 常量 DurationMs=300/FromScale=0.94/PeakScale=1.03/FinalScale=1.0/PeakKeyTimeFraction=0.7 | PopIn 0.94→1.03→1（QuinticEase 关键帧）；PopOut 200ms；ElasticPopIn 1→1.06→0.98→1 |
| StaggeredEntrance | StaggeredEntrance.cs | A1 错落进入 | 常量 RowDurationMs=200/RowStaggerMs=25/TotalCapMs=400 | 每行 Opacity 0.4→1+TranslateY 12→0；DelayForRowIndex 封顶 200ms（>8 行不拖尾） |
| HomeSphere 5 件 | Ui/Controls/HomeSphere/ | 见 §4 | — | — |

## 2. 动画件清单（时长/easing/常量及定义位置）
全部时长/曲线集中在 **`Ui/Themes/Common.xaml:28-49`**（声明"单一事实源"）：
- `swdm-MotionColor` 90ms linear（悬停颜色/阴影 α，皮肤感第一签名）— Common.xaml:29；消费：SwdmCard.cs:68-79、ModListItem.cs:95/144
- `swdm-MotionFast` 150ms QuinticEase（高度）、`swdm-MotionSlow` 250ms（箭头）、`swdm-MotionBase` 200ms（退出）、`swdm-MotionButtonIn/Out` 100/200ms、`swdm-MotionSmoothScroll` 300ms（⚠️近似 PCL2 OutFluent(6)）、`swdm-MotionPageOut` 110ms / `swdm-MotionPageIn` 30ms
- 页面进入/交错族（Common.xaml:38-45）：PageEnterFade 100ms、PageShift1 250ms(+5px)、PageShift2 350ms(+11px)、PageExitElement 70ms、StaggerIn 25ms / StaggerOut 15ms
- Easing：`swdm-EaseOutExtraStrong`=QuinticEase EaseOut ≡1-(1-t)^5；`swdm-EaseOutFluentWeak`（⚠️近似）；`swdm-EaseOutBack`=BackEase amp 0.5 — Common.xaml:46-48
- 阴影标量：`swdm-ShadowOpacityIdle` 0.07 / `swdm-ShadowOpacityHover` 0.4（≈5.7×，PCL2 MyCard.vb:67/176 实测）、`swdm-ShadowBlurRadius` 3、`swdm-ShadowOpacityMenu` 0.4、`swdm-CardShadowMargin` (-3,-3,-3,-4) — Common.xaml:51-57
- A1/A2/A4 常量定义在各自 cs（StaggeredEntrance.cs:19-29 / DrawerSlide.cs:16 / Overshoot.cs:15-28）；A5=TitleButtonHover（Ui/Chrome，另一专员域，常量 HoverScale=1.1、150ms，由 AnimationKitTests 守护）
- 帧采样门=AnimationFrameSampler（60 帧窗口/20fps 底线）
- **全链路标 `⚠️[参数待重标定]`（Common.xaml:7 等），grep 未见 D5.x 重标定回写** → 债

## 3. 主题令牌系统现状
**Light「薄荷清晨」构成**：#F6FBF7 底 + 白卡 + 薄荷绿 accent #3ED598 + 明黄 #FFC531 点缀 + 亮底深字（text.on_accent #052E1F 对 accent.500 实算 7.89，Refero Rainbow 同族糖果风；WCAG 实算回执 2026-10-03，Light.xaml:3-11）。
**令牌键全列（25 对 Color+Brush，Light 值）**：
- surface(6)：SurfaceCanvas #F6FBF7 / SurfaceCard #FFFFFF / SurfaceCardHover #F0FAF4 / SurfaceInput #FFFFFF / SurfaceRaised #FFFFFF / SurfaceSelected #DFF3E8
- stroke(5)：StrokeHairline #CFDCD3 / StrokeCard #C7D8CD / StrokeInput #AFC4B7 / StrokeHover #B8CCC0 / StrokeFocus #15835A
- text(5)：TextPrimary #23272E / TextSecondary #4A5560 / TextTertiary #646E78 / TextDisabled #8A919A / TextOnAccent #052E1F
- link(2)：LinkDefault #15835A / LinkHover #0F7A4D
- 语义(3)：Success500 #2F9E6B / Danger500 #C92E2E / Warning500 #E5A300
- accent(4)：Accent400 #59DFA6 / Accent500 #3ED598 / Accent600 #23B57F / AccentShadow #3ED598
Dark「薄荷夜」同键集：surface #0D1511/#14201A/#182721/#1C2E26/#22362C/#1E3A2C；stroke #22362C/#2A3A31/#37513F/#46584B/#3ED598；text #E8F5EE/#9FB8AB/#6E8579/#4A5A50/#072B1D；link #3ED598/#59DFA6；Success #43B581/Danger #F04747/Warning #FFC531；accent #6FE9B7/#3ED598/#2FB57F。Accent.xaml 只放 swdm-NeutralShadowColor #66000000。Common.xaml 非颜色标量：Radius 4/6/6/8、CardCollapsedHeight 40、ListItemHeight 42、TitleBarHeight 48、IconButtonSize 28、字号 14/13/12/11、swdm-SphereScrim #14000000@0.92（2.0.2 发布门唯一硬编码色违规整改，来自 SphereHomePage.xaml:71）。
**DynamicResource 全局换机制**：ThemeService.Apply(SwdmTheme) 先移除全部 `Ui/Themes/` 主题条目（保留 Common/Accent）再添加 Light/Dark pack URI（组件限定 URI 兼容测试驱动进程）；四不变量=App.xaml 单点合并 Common→Accent→Light（App.xaml:12-16）、swdm- 前缀、消费处 DynamicResource、不与 WPF-UI ApplicationThemeManager 并存（A8）。
**暗色/多主题**：支持。enum SwdmTheme{Light,Dark,FollowSystem}；FollowSystem=注册表 AppsUseLightTheme 探测（失败保守 Dark，ThemeService.cs:66-80）；默认 Light（D5.19/t62 用户亲定）。
**切换入口**：SettingsPage（Ui/Pages/Settings）三单选 → SettingsPageViewModel.Theme setter 即时 `_themeService.Apply`（即时预览，SettingsPageViewModel.cs:76-127）；ThemeService 由 MainShellViewModel.cs:205 注入。**持久化缺口**：ThemeService.cs:16 自述"持久化(IOptionsMonitor<ThemeOptions>)与系统主题跟随订阅延后到 D5.x"——SettingsPage 即时预览在位，保存落盘/系统主题变更订阅未在本次可读范围内证实（SettingsPageViewModel 保存逻辑跨域未读）。
**NoHardcodedColorTests**：断言=`src/Swdm2.App` 下全部 *.xaml（排除 Ui/Themes）不得出现引号内 `#[0-9A-Fa-f]{3,8}`，跳过 XAML 注释；运行=[WpfFact]→SP-3 UiTestsDriver 反射（`dotnet run --project tests/UiTestsDriver`）。**缺口**：①只扫 XAML 不扫 C# 代码后置（HomeSphereControl.xaml.cs:104 `#3ED598` 硬编码 + Color.FromScRgb 材质色绕过令牌，测试不感知）；②Common.xaml:8 声称"动画/几何标量仅允许本文件出现"无任何测试守护（SwdmCard 硬编码 CornerRadius 5/FontSize 13/BlurRadius 6→14 违反）；③例外白名单合理（图标 path Data、Transparent）。

## 4. HomeSphere（3D 球体主页）
实现：`HomeSphereControl`(UserControl) 内 Viewport3D（AutomationId=SphereHome_Host，ClipToBounds=False）+ GameBubble 对话泡泡（默认 Collapsed）+ EmptyHint 空态引导。
- **几何**：IcosahedronGeometry 二十面体细分（subdivision=3→20×4³=1280 三角面；level0=12 顶点/30 边；Positions 共享去重 + TriangleIndices + Edges 无向去重；归一化单位球，SphereHomeTests 断言拓扑不变量）
- **材质**：线框模型 DiffuseMaterial 半透明描边色 FromScRgb(0.18f,0.75f,0.87f,0.81f)+BackMaterial Transparent（无贴图区透明=液态玻璃由宿主页承载）；贴图模型方形 UV (0,0)(1,0)(0,1)，有瓦片=首瓦片 ImageBrush（KISS 单图起点，多图集留 D5.x），无图标=FromScRgb(0.9,0.24,0.84,0.6) 占位
- **相机常量核对**：构造器 `PerspectiveCamera(new Point3D(3.46,-2.66,5.32), new Vector3D(-2.81,3.11,-5.52), (0,1,0), 45)`（HomeSphereControl.xaml.cs:94-97）—**与交接 §5 t71（88752bf）及 sphere_framing.md:13-16 逐字一致 ✓**
- ⚠️**重大差异（静态分析）**：`ApplyCameraTransform()`（HomeSphereControl.xaml.cs:341-350）在 OnRender **每帧**把 Position/LookDirection 重写为球面轨道相机（CameraDistance=4.6，yaw/pitch）；`StartAnimation()` 由 SphereHomePage.xaml.cs:36 调用 → 构造器的 t71 取景常量在运行期仅首帧前有效，实际生效的是 4.6 距离轨道相机（yaw=0/pitch=0 时相机在 (0,0,4.6) 看球心，与 0.618W/0.58H 右下取景不符）。SphereCameraFramingTests 只断言构造器常量的投影几何（常量复制进测试），不覆盖运行期覆盖逻辑 → 守护盲区。因禁止 UI 自动化+未构建，未做动态验证；建议白天用 SphereCapture 工具或代码轨道核对。
- **相机交互**：鼠标移动=PointLight 光源（#3ED598 硬编码，Range 10，衰减 0.55/0.18/0.02=t71 白天提亮版；AmbientLight 白 0.4）投影到 z=1.6 前；左键拖拽=轨道旋转（OrbitSensitivity 0.008、摩擦 0.92/frame、pitch 钳 ±60°、拖拽暂停自转 6°/s）；点击（移动<6px）=RayHitTest 命中贴图瓦片→GameTileClicked 命令（宿主页跳 GameSelectPage）；悬停=瓦片顶点沿法向额外推 +0.012（视觉≈1.12）+ GameBubble 显示游戏名于命中点上方、移开复原
- **物理**：SpherePhysics 沿法向弹簧(SpringK 28)+阻尼(4.5)振荡；1/r² 鼠标场(MouseFieldStrength 0.045)；振幅钳 ±0.035；线刚性边约束(EdgeStiffness 60，投影 2 次，比例 0.1+maxStep 钳制——注释记录旧版 step5-7 指数发散修复）；CompositionTarget.Rendering 60fps 目标 + DispatcherTimer(50ms) fallback

## 5. PCL2 对标量化（逐条文档 vs 代码）
| 指标 | 文档口径 | 代码现状 | 判定 |
|---|---|---|---|
| 悬停 90ms | visual_system:213/539（MyCard.vb:181）90ms linear | Common.xaml:29 swdm-MotionColor=0:0:0.09，SwdmCard.cs 消费 | ✓ 一致 |
| 阴影抬升 0.07→0.4 | visual_system:213/541（MyCard.vb:67/176）α 0.07→0.4 | Common.xaml:53-54 + SwdmCard.cs:76-79（α 动画）| ✓ 一致；但 BlurRadius 文档表(visual_system:233-237 写 6→14)与代码硬编码一致而 **Common 令牌 swdm-ShadowBlurRadius=3 无任何消费者=死令牌** |
| 色阶 8 级 | 仓库内无"8 级色阶"任何出处（grep swdm2/docs 零命中） | surface 令牌实为 **6 级**（canvas/card/cardhover/input/raised/selected）；visual_system:121-124 文档 z 轴阶梯仅 **4 档**（z0 画布/z1 卡片/z2 悬停/z3 输入弹层） | ✗ "8 级"断言不成立；若指 1.x design_tokens 体系需换源复验 |
| A1 错落 25ms×交错/总 400ms/单行 200ms | visual_system:457/563 | StaggeredEntrance 常量逐字一致 | ✓ |
| A2 抽屉 300ms | visual_system:563 | DrawerSlide.DurationMs=300 | ✓ |
| A4 0.94→1.03→1 300ms BackEase（片幅 1.3） | visual_system:563 | Overshoot 常量一致；但关键帧用 **QuinticEase**（非 BackEase），BackEase 只在 ModListItem 勾选条/Elastic 备选出现 | △ 方向一致，easing 实现与文档表述有差 |
| A6 圆弧 卡 8/钮 6/输入 4/泡泡 6 | visual_system:462（绑 swdm-Radius* 契约扫描） | 令牌存在（4/6/6/8，AnimationKitTests 守护）但 **无任何控件消费**：SwdmCard 硬编码 5、ModListItem RectBack 6、Hint 2、GameBubble 6、SmartScreenHintCard 6（注释沿用旧"radius.sm 5"口径） | ✗ 令牌-消费断裂 |
| 页面过场 130ms 交换+30ms 进入 | 交接 §A4；交接 §D 又写 110ms 两段式 | Common 令牌 MotionPageOut=110ms / MotionPageIn=30ms；PageTransitionOrchestrator 属 Navigation 域（未读） | △ 交接报告自身口径漂移（130 vs 110） |
| 菜单阴影 0.4/4/2（PCL2 Application.xaml:487） | visual_system:387 | Accent.xaml #66000000 + 注释"待重标定" | ✓ 方向一致（标待标定） |

## 6. 设计文档现状（替代不存在的 docs/design）
实际文档矩阵：`visual_system_2.0.md`（视觉真源：21 令牌双模式表+WCAG 实算、§2.1-2.9 组件规格、§2.10 动画清单 A1-A6、§5 PCL2 对照表、六清单验收）覆盖最全；`design_baseline_2.0.md`（技术栈选型基线）；`process/sphere_framing.md`（取景参数+像素证据链+复跑方法）；`process/contrast_real.md`；`process/button_sweep_2.0.md`（217 元素全表）；PCL2 研究在根 `docs/research2/`（pcl2_pages/modules_controls/xaml_patterns）。缺口：①无独立 design_tokens 单源文件（1.x "文档=QSS=TOKENS 三副本一致性"退化成 visual_system+字典+测试三角，见 visual_system:179-188）；②无视觉语言研究类文件；③令牌与代码同步缺口见 §5（A6/BlurRadius 死令牌、C# 硬编码色）；④全链 ⚠️[参数待重标定] 无闭环回写。

## 7. DeadButton 测试（死按键禁止交付纪律）
`GoBackDeadButtonTests`（2 测）= t62 死钮 bug 回归：用户实锤点"浏览工坊"后"‹ 返回"钮仍 DISABLED；根因=计时器式切页结束后不触发 CommandManager.RequerySuggested，钮停在初始禁用态；修复=PageNavigationService.PushContentDirect(GoBack/Initialize 路径)+Navigate enterTimer 结束处三处 InvalidateRequerySuggested + ViewModelBase.RaisePropertyChanged 统一传播（同病治理 Pause/NextPage 等非恒定 CanExecute 命令）。测试钉逻辑层不变量：Navigate 推栈后 BackStackDepth>0 且 cmd.CanExecute=true；GoBack 弹栈后回 0 自动禁用（不自相矛盾）；测试合并 Common.xaml 资源防键缺失。覆盖现状=仅 GoBack 返回键一条链（Navigation+VM 域代码由另一专员管）；"每个按键每页真实有效"用户级纪律的全量守护在 `Sweep/ButtonSweepDesktopTests`（217 元素/8 页，qa 域）。沙箱真实鼠标不路由=桌面复跑条款。

## 8. 与交接报告逐条核对（本子域声明 vs 现状）
**一致**：①§A4 "Ui/Themes=Light(薄荷清晨)/Dark/Accent/Common+ThemeService(DynamicResource 全局换；NoHardcodedColorTests 守护)"✓；②§A4 控件清单全部存在且描述相符（SwdmCard/ModListItem/Hint/SmartScreenHintCard/SmoothScroll\*/AniHelper/AnimationFrameSampler/DrawerSlide/Overshoot/StaggeredEntrance）✓；③§A4 HomeSphere 四件+相机 pos(3.46,-2.66,5.32)+look(-2.81,3.11,-5.52) 构造器逐字一致 ✓（SphereCameraFramingTests 4 断言守护）；④§B4 本子域 10 个测试文件全部在位 ✓；⑤Ui 全绿基线=qa-regression-A 22:53 复测 Ui 逻辑层 15 前缀 161 测全绿（qa 域实测，非本专员自跑）✓。
**差异**：①报告 §A4 "PCL2 式过场 **130ms** 交换" vs Common 令牌 MotionPageOut=**110ms**（报告 §D 自身又写 110ms 两段式）——130ms 无对应物；②报告 §A4 HomeSphere "**拖拽加速旋转**" vs 代码为轨道旋转+惯性摩擦（0.92）+常量自转 6°/s，"加速"表述不精确；③报告 §5 t71 "|pos| 5.72→**7.6**" vs 代码 pos 模长实算 **6.88**（sphere_framing.md:29 同写 7.6→该文档自身交付参数表与|pos|行自相矛盾）；④**相机常量被 ApplyCameraTransform 逐帧覆盖**（见 §4），报告"相机=88752bf"只对构造器成立；⑤测试目录多一级 `Tests/`（B4 描述省略）；⑥v1.4 A6"卡 8"令牌存在但 SwdmCard 硬编码 5——报告未声明此缺口（属 doc/code 层面）。

## 9. 遗留问题与技术债（证据 file:line）
1. **HomeSphereControl.xaml.cs:341-350** ApplyCameraTransform 每帧覆盖 t71 取景常量；构造器常量（:94-97）成死代码；SphereCameraFramingTests 复制常量=双真源漂移风险，且不覆盖运行期轨道相机（:361-369 只断言构造器投影）。
2. **HomeSphereControl.xaml.cs:104/110/190/238** 光源 `#3ED598`、AmbientLight、线框/占位材质 FromScRgb 全部绕过令牌系统→主题切换不作用于球体；NoHardcodedColorTests 只扫 XAML 不扫 .cs=守护盲区。
3. **SwdmCard.xaml:15/24、xaml.cs:78-79**：CornerRadius 5/BlurRadius 6→14/ShadowDepth 2→5 等硬编码标量未绑令牌；`swdm-ShadowBlurRadius=3`、`swdm-RadiusSm/Md/Lg` 无任何消费者（死令牌）；Common.xaml:8"几何/动画标量仅允许本文件"约束零测试。
4. **全链 ⚠️[参数待重标定] 未闭环**（Common.xaml:7/29-49/51-57、Dark.xaml:11、SmoothScrollViewer.cs:10-12、SmoothScrollAttach.cs:15/59-60、HomeSphereControl.cs:25-30、SpherePhysics 常量）：D5.x 视觉标定任务无交付证据。
5. **ThemeService.cs:16**：ThemeOptions 持久化与系统主题变更订阅未证实落地（SettingsPage 即时预览在位，保存逻辑跨域未读）。
6. **SettingsPageViewModel.cs:39** 默认 `_theme=Dark` vs ThemeService.cs:30 默认 Light（构造器 :296 回填 Current，依赖构造顺序=Dark 初始态闪烁风险）。
7. **SmoothScrollViewer.cs:10** 曲线近似债：PCL2 OutFluent(6) 带初速度缓动 → QuinticEase EaseOut（无初速度项），注释自承"⚠️近似 t2 §6"。
8. **ModListItem.xaml.cs:108-128** PlayCheckGrow 用 Width 0→2→5 近似"40%/60% 双段生长"，spec 语义与实现隔一层（注释自承）。
9. 跨域交接点：A5 TitleButtonHover 在 Ui/Chrome（另一专员），其常量由本域 AnimationKitTests 守护——边界清楚但测试交错。
10. 工具层：glob/grep 在此项目超时；read auto-review 间歇 502（均重试成功）；盘点全程只读，未写任何项目文件。

## 10. 2.1 新闻模块复用性观察（列表页+详情阅读+收藏，薄荷清晨 Light、卡片层级、错落进入）
**可直接复用**：
- **SwdmCard** → 来源/分类分组卡（折叠 40px 标题态+展开内容）几乎零改造；顺手把 CornerRadius/FontSize/BlurRadius 改绑令牌可清债 #3
- **ModListItem** → 新闻列表行：行高 42、主标题 13(TitleSm)+副标题 11(Caption) 的双行层级正好容纳"标题 / 来源·时间"；IconPresenter 34×34=缩略图通道；悬停 RectBack 浮层+整行按下 0.98+按钮组悬停淡入（收藏钮天然落位）
- **StaggeredEntrance** → 列表错落进入（25ms×N/总 400ms 封顶，刷新即用）
- **Overshoot.PopIn** → 详情页/收藏反馈弹层入场；**DrawerSlide** → 分类/来源筛选抽屉
- **SmoothScrollAttach** → 长新闻列表平滑滚动（A2 不变量④不破坏虚拟化，新闻流尤其重要）
- **Hint** → 离线/限流/来源缺失提示（四档语义色已接令牌）；**AniHelper** 颜色动画 Completed 回绑 DynamicResource=换主题不丢绑
- **信息层级令牌组合**（可行）：标题 TextPrimary+13 Bold；来源/时间 TextSecondary/TextTertiary+11；摘要 TextPrimary+12（CharacterEllipsis 已内建）；卡底 SurfaceCard→悬停 SurfaceCardHover+StrokeCard/StrokeHover；未读徽章 Accent500+TextOnAccent 深字(7.89✓)；收藏星 Accent400↔Accent600（90ms 颜色动画）；空态照 HomeSphere EmptyHint 范式、诚实降级照 SmartScreenHintCard 范式
- **KISS 界线**：ModListItem 图标位仅 34×34，新闻封面若要 16:9 大图需新控件（建议新增 NewsCard 而非硬改 ModListItem，避免破坏 mod 列表契约测试）
- 兄弟结论佐证（gui 域 A 号/研究域）：Browse VM 加载状态机/错误映射 70-80% 可照抄；NewsPageViewModel+NewsItem record 平铺 ViewModels/ 根目录；GameSelect 防抖在途取消复用；ISteamNews/GetNewsForApp v2 匿名 200 实测=零账号数据源；IA 重构后新闻=某游戏下级分区（DEV_PLAN 支柱①），新闻卡应按游戏分区组织而非全局时间线
- 注意（用户纪律）：每页每个按键真实有效——收藏/筛选/详情返回钮须接入 GoBackDeadButtonTests 同款 InvalidateRequerySuggested 纪律 + ButtonSweep 覆盖

---
（记忆义务转述：本轮为只读盘点，已把"SWDM 2.x 控件/主题/HomeSphere/动画子域只读盘点完成（含 docs/design 不存在、HomeSphere 相机常量被逐帧覆盖、A6 令牌零消费三项关键发现）"写入今日日志 memory_log，kind=fact。报告完。）
