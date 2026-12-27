# GUI 构建域 · 接手报告 + 2.1 开发计划草案（草稿 · 待 wave 回收填数）

- **域负责人**：gui-lead（DSH Team · 向 captain/lead 汇报）
- **日期**：2026-10-08（夜间工作时段）
- **状态**：**终判 v0.7**（2026-10-09 · 收口承接者 · 吸收 wave2c-1/2 读图证据+E1 重跑）——R 矩阵 16 行终判定稿：已实现 6（R1/R3/R6/R10/R11/R12）/部分 9/未实现 1（R15）；wave2c-1（e2e_shots 01-04 全部读图采信）+wave2c-2（05/06/07 共 19 张全部读取成功、4 张经 2-3 次重试、零返妄）已吸收；E1 重跑成果=PCL2 动画与过渡系统参考档 `gui_pcl2_ref.md`（A1 E2 结论整理+A2 五项补做+A3 可迁移清单 M1-M12）；遗留缺口显式化见 §4.2（R12 图标三偏差待 v8/v9 截图、R13 圆角不可判、R15 未实现）
- **范围**：`swdm2/src/Swdm2.App/{Ui,Views,Chrome,Navigation}/**`、`docs/design/**`、UiTests 下 {Themes,Controls,Transition,Animation,HomeSphere,ZZChrome,ZZNavigation,DeadButton}
- **纪律**：本轮只接手+规划；不写产品代码、不修 bug、不写新测试、不 commit。构建/驱动执行权=qa 域串行窗口（captain 22:0x 裁定）。

## §0 方法与证据等级

**现状判定口径**（每条 R / 每项现状均须标注其一）：
- **已实现**：代码存在 + 有验证证据（逻辑测试/物理输入实测/截图）
- **部分**：代码存在但形态与用户原文要求有偏差，或验证不全
- **未实现**：代码不存在
- **未验证**：代码存在但无任何用户端验证证据（"测试绿但桌面崩"类教训的反面防线）

**证据等级**（采信顺序）：
1. 代码位置（文件:行 / commit）
2. 过程实测文档（`swdm2/docs/process/` 链：button_sweep / e2e_2.0.1 / sphere_framing / contrast_real / instruction_check / review_2.0_*）
3. 截图（`process/shots/`，read_image 经 modlens 视觉桥读取，2026-10-08 21:50 恢复可用）
4. 物理输入实测（真实鼠标/键盘；夜间不可跑，日间补）
5. 几何量化兜底（mapTo 相对坐标+显式断言——读图不可用时的备用口径）

**团队建制（wave 化派活——subagent 运行中不可寻址，指令须下单时写全）**：
- wave1（21:35–21:59 派出）：A=页面与导航盘点（030d535f，**23:05 回收**，归档 gui_inv_a.md）/ B=控件·主题·HomeSphere·动画盘点（770df2e5，**23:05 回收**，归档 gui_inv_b.md）/ C=UI 设计模式研究（a48cfb66，**22:50 回收**，归档 gui_research_c.md）
- wave1 增补：D=R1-R16 存量证据收集（7b20651d，**22:4x 运行中失败无收尾**，已重派 D2=669bec3e，**在途**）
- wave2（待 A/B/D2 回收后派出）：R 条目定点审计（read_image 截图核对 + 几何量化：R6 Chrome 按钮尺寸、R4 排序逻辑、R3 标题串、R14 球体子项逐条等）

**数据采信纪律**：健康度只引 qa 域 `takeover_2.1/raw/` 四件套权威值 + 2.0.2 归档基线；wave1 A 自行执行的构建/测试数字一律不采信（构建串行令前下达的指令，存在 obj 锁假红污染风险）。

## §1 域现状（wave1 A/B 已回收 · 全文见 `gui_inv_a.md` / `gui_inv_b.md`）

- **1.1 页面/视图/Chrome/导航（A）**：PageBase 基类（State 状态机 Empty/Loading/Content/Exiting+动画钩子）下 **9 可导航页**（4 Pages：SphereHome/WorkshopBrowse/Download[孤立]/Settings + 5 Views：GameSelect/ModDetail/Downloads/Library + 三 Dialog）+3 弹窗。Chrome=WindowStyle None+声明式 WindowChrome（CaptionHeight 48/Resize 8/CornerRadius 6）+48px 自绘标题栏（BtnLogo/BtnClose/BtnMin 各 28×28，IsHitTestVisibleInChrome+TitleButtonHover scale 1→1.1/150ms）；CustomChromeFallback=**零调用死代码**（有意保留的 fallback 条款，handover 描述误导见 §2）。Navigation=PageNavigationService 单例（ContentControl 容器替换、`Stack<Func<PageBase>>` 工厂快照返回栈、死钮修复=两处字面 InvalidateRequerySuggested 覆盖 Navigate/GoBack/Initialize+SwapDirect 三路径、DispatcherTimer 推进）；导航可达性：导航条 8 全局键 + 页面内出口链（SphereHome→GameSelect/Settings 等）+ **Ui/Pages/Download/DownloadPage 零入口=孤立页**。过场=PageBase 交错进入（stagger 25/15ms、fade 100ms、双段位移 250/350ms、退出 70ms）+PageTransitionOrchestrator 四相状态机（唯一消费者=SphereHomePage.OnGameTileClicked 贴图点击→前进四相→450ms→SwapDirect，失败降级直接导航）。
- **1.2 控件与动画件（B）**：Ui/Controls 12 件（SwdmCard[90ms 四路悬停：色/箭头/阴影 α 0.07→0.4/BlurRadius 6→14]、ModListItem[行高 42 双行层级]、Hint[四档语义]、SmartScreenHintCard、SmoothScrollViewer/Attach[300ms 平滑、A2 不变量④]、AniHelper[命名轨道+Completed 回绑 DynamicResource]、AnimationFrameSampler[60 帧窗口/20fps 底线]、DrawerSlide[300ms]、Overshoot[0.94→1.03→1/300ms]、StaggeredEntrance[25ms 交错/总 400ms 封顶]）+HomeSphere 5 件。动画常量全集中在 `Ui/Themes/Common.xaml:28-49`（单一事实源声明）。
- **1.3 主题令牌系统（B）**：Light「薄荷清晨」（#F6FBF7 底+白卡+薄荷绿 #3ED598+明黄 #FFC531）+Dark「薄荷夜」**各 25 对 Color+Brush 令牌**（surface 6/stroke 5/text 5/link 2/语义 3/accent 4）；ThemeService.Apply 先移除主题条目再加 pack URI=DynamicResource 全局换；SwdmTheme{Light,Dark,FollowSystem}（注册表探测，失败保守 Dark），默认 Light；切换入口=SettingsPage 三单选即时预览（持久化未证实落地=债）。**NoHardcodedColorTests** 守护=全部 *.xaml（排除 Ui/Themes）禁引号内 #hex；三缺口：只扫 XAML 不扫 C#（HomeSphereControl.xaml.cs:104 `#3ED598` 绕过）、Common.xaml 标量单源约束零测试、白名单合理。
- **1.4 HomeSphere（B）**：IcosahedronGeometry 细分 3=1280 三角面（12 顶点/30 边 level0，SphereHomeTests 拓扑断言）；相机构造器常量 pos(3.46,-2.66,5.32)+look(-2.81,3.11,-5.52) **逐字一致 ✓** BUT 见 §5 技术债 #1（ApplyCameraTransform 每帧覆盖=构造器成死代码）；光源=PointLight 鼠标跟随（Range 10）+AmbientLight 0.4；拖拽=轨道旋转（灵敏度 0.008/摩擦 0.92/pitch 钳 ±60°/拖拽暂停 6°/s 自转）；点击<6px=RayHitTest→GameTileClicked；悬停=瓦片法向推 +0.012+GameBubble 游戏名；物理=弹簧(SpringK 28)+阻尼(4.5)+1/r² 鼠标场(0.045)+振幅钳 ±0.035+线刚性边约束(60)。
- **1.5 测试矩阵（A+B）**：域内 10 测试文件全在位（实际多一层 `Tests/` 目录）；三族环境门（ZZChrome/ZZNavigation/Feature）=驱动裸 Application 缺 Light/转换器+XamlReader vs BAML+STA 无 Dispatcher 帧+单进程共享状态——**非产品缺陷**（A 静态实证）；Ui 逻辑层基线=qa 复测 161/0（见 §3）。
- **1.6 设计文档现状（B）**：**`swdm2/docs/design/` 不存在**（任务书前提修正）；真源=`swdm2/docs/visual_system_2.0.md`（21 令牌双模式+WCAG 实算+组件规格+动画清单 A1-A6+PCL2 对照表）+design_baseline_2.0.md+process/{sphere_framing,contrast_real,button_sweep}.md；根 `docs/design/`（design_tokens/visual_language_study，1.x QSS 谱系数值被 2.0 继承）由 C 研究读过。缺口：无独立 design_tokens 单源文件、无视觉语言研究类文件、令牌-代码同步缺口（A6/BlurRadius 死令牌、C# 硬编码色）、全链参数待重标定无闭环回写。

交接报告工程地图要点（对接核对基准）：Navigation=PageNavigationService+PageTransitionOrchestrator（130ms/30ms 过场——**实为 110ms/30ms，见 §2 差异 ①**）；Pages/Views/Chrome 清单与现状一致（除 Chrome 死代码描述）；控件/HomeSphere/相机常量与现状一致（除相机被逐帧覆盖）。

## §2 与交接报告声明核对差异表（A/B 双源核对 · 130ms=双证）

| # | 交接报告原文 | 代码现状 | 判定 |
|---|---|---|---|
| ① | §A4「PCL2 式过场 **130ms 交换**+30ms 进入」（§D 又写 110ms 两段式，自相矛盾） | `swdm-MotionPageOut=110ms`/`MotionPageIn=30ms`（Common.xaml:36-37）；ChromeCompositionTests:145 断言 110/30；PageNavigationService.cs:15 注释「110→30ms」 | **报告失真**（A+B 双证）。gui 域一律采用 110/30 口径 |
| ② | §A4「自绘标题栏 **CustomChromeFallback+TitleButtonHover**」 | CustomChromeFallback=**零调用死代码**（有意保留 fallback 条款，MainWindow.xaml:26 注释「默认不挂」）；实际=WindowChrome 声明式+自绘标题栏+TitleButtonHover | 描述误导（死活代码并列）。handover 需修正 |
| ③ | §A4 HomeSphere「**拖拽加速旋转**」 | 轨道旋转+惯性摩擦（0.92）+常量自转 6°/s | 表述不精确 |
| ④ | §5 t71「\|pos\|→**7.6**」+球心 0.618W/0.58H 右下取景 | 构造器 pos 模长实算 **6.88**（sphere_framing.md:29 同写 7.6=该文档自相矛盾）；**且 t71 取景被 ApplyCameraTransform 逐帧覆盖**（CameraDistance=4.6 轨道相机） | 双重差异：数值漂移+运行期取景失效（见 §5 债 #1） |
| ⑤ | §A4 相机=88752bf 取景已交付 | 仅构造器成立，运行期生效的是 4.6 距离轨道相机；SphereCameraFramingTests 复制构造器常量=守护盲区 | **部分实现/未验证**（R14/R15 判定关键输入） |
| ⑥ | §B4 测试路径 | 实际多一层 `Tests/`（tests/Swdm2.UiTests/Tests/{...}/） | 路径微差（已修正盘点口径） |
| ⑦ | §A4 A6「卡 8」圆弧 + v1.4 radius 口径 | 令牌 swdm-Radius*=4/6/6/8 存在但**零控件消费**（SwdmCard 硬编码 5 等） | 令牌-消费断裂（R13 判定关键输入） |
| ⑧ | §A4「PCL2 色阶 8 级」对标 | 仓库内无"8 级"出处（grep 零命中）；surface 令牌实为 **6 级**、文档 z 轴阶梯 4 档 | **"8 级"断言不成立**（若指 1.x design_tokens 需换源复验） |
| ⑨ | §A4 Chrome 描述中的 PageTransitionOrchestrator 归属 | 文件在 `Navigation/` 但命名空间 `Swdm2.App.Ui.Navigation`（与 PageNavigationService 的 `Swdm2.App.Navigation` 混存）；Views/DownloadsPage（活）与 Ui/Pages/Download/DownloadPage（孤立）并存 | 报告未披露的结构断裂 |
| ⑩ | 报告第 4 行 "origin/main=0fe2624" | 实测 origin/main=**925d0d9**=HEAD | 文档轻微过期（本人核查） |

**一致项**（不再列表）：Ui/Pages+Views 文件清单全对；PageNavigationService 死钮修复三路径语义一致；PageTransitionOrchestrator+三测试族存在；SettingsPage OneWay 修复在位（bdaa9c8）；ModDetail 粘性底栏（84ea955）；StartGame=steam://run/{appid}（t67）；SP-3 驱动模式；Light 默认+ThemeService 换皮；控件/HomeSphere 四件清单全对；相机构造器常量逐字一致。

## §3 健康度（qa 权威复测 23:05 · raw 18 份 txt 落盘 · 本域只引权威值）

- 3.0 基线口径：2.0.2 归档基线 = Core 72/0 + Downloads 84/0 + Steam 174/0 + Ui 逻辑层全绿。
- 3.1 **qa-lead 权威复测结果（白板 23:05）**：Core 72/0 + Downloads 84/0 + Steam 174/0（含 Online/Real 夜间全过）+ Ui 逻辑层 **161/0/0（15 前缀）**。零回归，无白天补跑必需项。e2e 七通一拦（唯一拦=沙箱 ACL 环境门，用户真机不受限）。
- 3.2 **构建门**：qa clean Release 双跑门通过（R1 0-0/7.26s、R2 0-0/3.96s，10 项目全量重编）。**gui 域构建/驱动限制 23:1x 解除**（lead 通知），后续按本域节奏自行排，保持串行习惯。
- 3.3 中间态污染记录（不引）：qa 复测过程中 Core 60/12（%LOCALAPPDATA%\Temp swdm2_* UnauthorizedAccess 环境假红）+ Downloads 74/10（9 UA+1 TrueException 待核）——并行构建/沙箱 ACL 所致，非产品 bug。
- 3.4 旁证（不采信为权威门）：sysfeat-B 21:53 全解决方案 Debug 增量 0-0（11.48s）；gui 域 A 专员 23:0x Debug 增量 0-0（1.78s，`gui_a_build.txt`）——串行令前下达的指令，仅记为旁证。

## §4 R1-R16 逐条对照差距清单（核心增量 · D2 存量证据+wave2b 代码定点+wave2c-1/2 读图证据均已吸收 · **终判 v0.7**）

格式（每条）：**R# 用户原文要求** → 2.0.2 现状判定 / 证据（代码+截图+实测） / 证据缺口 / 2.1 补齐任务（验收判据+验证方式+跨域依赖）。

captain 转述的用户原文要点（审判依据，逐字对照）：
- R1 新手旅程（进→下载mod→输入游戏名→确认选择）每步有反馈、无死钮——"确认选择无响应"=当年最大罪状
- R2 工坊条目必须有缩略图/图标
- R3 条目标题不加"mod"冗余前缀
- R4 默认排序不把"剧情作品"类前置，默认=用户关心维度（热度/名字）
- R5 工坊页内快捷切游戏（不退出）
- R6 窗口右上"-"和"*"按钮适当放大
- R7 页面/下级 GUI 切换动画：从上到下渲染、半透明→凝实；"拉抽屉"下拉动画
- R8 进 mod 详情：左侧选项卡文字先左移虚化→选项卡向左拉取消失，让出主页面
- R9 切主页/下载/设置：左侧选项卡向右拉出+内容从上到下向右拉取、半透明→凝实
- R10 运动物理：快→减速→停止→过冲后回退（回弹）
- R11 配色"活跃、轻松、轻盈"
- R12 主页默认游戏卡（左侧选项卡）：i 游戏名 ii 游戏图标（位于名上方） iii"开始"选项/按钮 iv"下载mod"快速通道；无默认游戏时显示"无默认游戏，前往设置"
- R13 gui 边缘圆弧连接
- R14 球体细则：点线连成三角面；三角面贴游戏图标（贴图边缘紧贴线段）；无贴图处透明+液态玻璃感半透明黑底；无鼠标时缓顺时针转；节点沿直径小振幅上升下降且影响邻居（影响∝距离平方倒数、线刚性）；透视远暗近亮；鼠标=光源；鼠标拉取加速旋转；贴图悬停放大+点击跳该游戏 mod 选择页+背景填充该游戏图标（虚化半透明液态玻璃）；贴图下方对话泡泡显示游戏名；鼠标移开复原
- R15 页面切换钮在上部选项卡中部；切换时球体透视向后移动虚化消失，左侧选项卡文字先左移虚化消失再选项卡向左拉取消失
- R16 所有按钮（含次级页面）全测试、都要有反馈、都要截图

**§4.0 数据侧事实（captain 22:5x 转发 steam-net 静态核对，gui 域判定须对齐）**：
- R4 默认排序现状=**服务端订阅最多**：`WorkshopBrowseQuery.SortKey` 本地默认 Title，但 `CommunityWorkshopBrowseSource` 实际硬编码 `browsesort=totaluniquesubscribers`（SortKey 断裂+口径不一致=双 defect，**已判 steam-net 域 2.1 修，非本域债**）。"剧情作品前置"口径待 steam-net 白天复验，本轮不采信。
- shared.akamai 优选在 `SteamHttpClientFactory` 无实现（弯路嫌疑）→ App 层图片链路（R2 缩略图加载）是否有对应 CDN 优选/回退实现=A/B 盘点确认项，结果进 §5.5。

**R1-R16 判定矩阵（终判 v0.7 · A/B/C 代码证据+D2 存量证据+wave2b 代码定点+wave2c-1/2 读图证据合判；e2e_shots 实际路径经 glob 确认=`swdm2/tests/UiTestsDriver/bin/Debug/net8.0-windows/e2e_shots/`；shots/ 批 D2 实测零可用（见 §4.1）；判定口径见 §0）**

| R# | 要求（原文要点） | 判定 | 证据 | 缺口/原因 | 2.1 补齐（验收判据+验证方式+跨域依赖） |
|---|---|---|---|---|---|
| R1 | 新手旅程每步反馈、无死钮（"确认选择无响应"=当年罪状） | **已实现** | D2：e2e 七通一拦物理输入全程复跑（STEP1 启动 0.6s→选游戏 7-8.3s→真源 30 条目→详情真名→物理入队 5.6s，终局 b4fe1cc）；确认钮 enabled 守卫+StatusHint"已选择：X"反馈；A：可达性链完整+死钮修复三路径+GoBackDeadButtonTests；**wave2c-1**：e2e_shots 01-04 全部读图采信；**wave2c-2**：05_detail×9/06_download_row×6/07_download_state×4 共 19 张全部读取成功（4 张经 2-3 次重试、零返妄），v9 详情真名 xdReanimsBase+三重诚实来源标注+任务行实拍闭环 | 下载完成落盘=沙箱 ACL 环境门（用户机不受限）；首次启动未绑定引导路径无专门 e2e 串联；sysfeat 域实锤=GameSelect 确认流不 Bind 默认游戏（2.1 修） | 确认流 Bind 修复（sysfeat 主责）；首绑引导 e2e 串联；纳入新链 button_sweep 扩展 |
| R2 | 工坊条目必须有缩略图/图标 | **部分** | wave2b：槽位在位（WorkshopBrowsePage.xaml:147-158，48×48 Image Source=PreviewImageUrl+无图占位"暂无封面"诚实，HasPreview 单测）；真源两路填充（CommunityWorkshopBrowseSource.cs:186 社区 HTML PreviewUrl+StoreSearchWorkshopBrowseSource.cs:155 TinyImage=CDN 网络图通道）；SampleData null 占位；D2：e2e 真源 30 条目物料化 | §2.3 line 283 三通道规格仅网络通道部分落地（SVG path/位图通道+7 天缓存+Fallback 全无，GeometryConverter/ImageCache grep 零命中）；**ModListItem 零宿主=死亡组件**（IconPresenter"三通道宿主页注入"无宿主，全 App 零使用点，违反"非必要不添加/添加必须有效"纪律，§2.3 验收 287 无法完成）；实际渲染截图证据缺（**wave2c-1/2 已读未升级**：wave2c-2 详情页 9 张无封面无占位=R2 无升级证据；关键证据在 04 浏览页批次，wave2c-1 已读 04 但未产出缩略图渲染结论=遗留待补） | 2.1：真实条目走一次+截图（wave2c）；三通道/缓存规格按三原则讨论组裁决（实现或裁剪）；ModListItem 零宿主处置=接入或删减（与 §6.2 新闻复用决策耦合——新闻列表若用 ModListItem=接入机会） |
| R3 | 标题不加"mod"冗余前缀 | **已实现** | D2：假前缀 t67 已修复（"Mod #123456·剧情作品"→名字优先+类别副标题后置），e2e STEP4 详情真名复验（xdReanimsBase 社区真实标题）；**wave2c-2 复核**：05_detail 9 张真名 xdReanimsBase 逐字直读无 mod 前缀（三重诚实来源标注在位）——**维持已实现含瑕疵注记**：瑕疵=行内标题与状态文本无分隔 | 浏览列表条目标题文本直读记录缺（wave2b grep 补；wave2c-2 仅覆盖详情页，04 浏览页批次未产出标题串结论=遗留） | wave2b/c 双补；若列表层仍有前缀=数据层清理 |
| R4 | 默认排序=热度/名字，不前置剧情作品 | **部分** | wave2b：排序逻辑层完整（VM SortKey=UpdatedAt(:54)+SortDescending=true(:61)+SortKeyAsIndex 桥 77-86 三键 Title/Subscribers/UpdatedAt+排序执行 399-408+重置 307-308；BrowseSortKey 枚举）；数据侧=服务端订阅最多（§4.0） | **SortCombo 下拉项从未填充=空壳**（WorkshopBrowsePage.xaml:81-83 无 ComboBoxItem/ItemsSource，对照 PageSizeCombo:97-104 有 4 项；.cs 全 79 行无引用；全 grep 仅命中声明与注释）→**用户无法切换排序键**（一行 XAML 级缺陷但完全阻断操作）；默认口径双真源漂移（VM=UpdatedAt desc vs 服务端 browsesort=订阅最多）；visual_system 无排序规格基线 | 2.1 最高优先补齐之一：SortCombo 补 3 个 ComboBoxItem（标题/订阅数/更新时间）或绑 ItemsSource+实测切换生效；默认口径裁决（UpdatedAt vs 订阅）+Steam-net SortKey 断裂双 defect 已判 2.1 修 |
| R5 | 工坊页内快捷切游戏（不退出） | **部分** | D2：SwitchGameButton t67（switchGame 回调注入才 enabled）+桌面命令链 Browse_TopBar_SwitchGame PASS（切换→SearchBox 出现）；A：顶栏 switchGame→GameSelect | 命令链口径非物理鼠标（沙箱前台锁吞）；e2e 未串联该钮 | 快切纳入新 e2e 分支+物理实测 |
| R6 | 右上 -/* 按钮适当放大 | **已实现** | D2：instruction_check #1 ✅（TitleButtonHover.cs t55 A5 587e48c+BtnClose/BtnMin 显式 ScaleTransform hover 1.1/150ms Quintic，t62 稳固声明）；A：28×28+IsHitTestVisibleInChrome | 视觉效果无截图证据（shots/ 零可用）；物理 hover 实测无记录 | wave2c 若含标题栏则量化；日间物理 hover 复验 |
| R7 | 切换动画=从上到下渲染+半透明→凝实+拉抽屉下拉 | **部分** | D2：instruction_check #2 🟡（PageNavigationService RunExit+110ms swap→30ms 凝实+双段位移+OutBack 回弹 stagger；DrawerSlide 仅设置页 Custom 抽屉）；B：动画件族 | 页面级"抽屉下拉"未统一（排期 D5.20 未做）；运行时行为静态截图不可证无录屏；参数待重标定（债#4） | 2.1 按用户原文统一抽屉/过场语言+新栈实测标定 |
| R8 | 进详情：左选项卡文字先左移虚化→选项卡左拉消失 | **部分** | D2：instruction_check #3 🟡（Orchestrator 四相 TextFade/TabDrawer/MainYield/DetailEnter 可断言相序；t62 已接线 SphereHome 贴图点击→前进三相 LeftTabStrip+SphereHostControl，失败降级）；A：编排目标=LeftTabStrip_Inner/LeftTabStrip | **左侧选项卡条存在**（MainShell_Nav_*Button，D2 记录+A 的 LeftTabStrip 编排目标吻合——修正本域早前"无左选项卡"误判）；浏览条目"详情"钮是否同走编排器未记录；相序运行时视觉未验证 | 2.1 详情进入全走编排器+相序按 R8 原文；录屏/逐帧验证 |
| R9 | 切主页/下载/设置：左选项卡右拉出+内容上到下拉右+半透明→凝实 | **部分** | D2：同 R7/R8 通用过场机制+e2e STEP2/3 RealClick 导航物理级（页面切换发生）；A：PageBase 交错+110/30ms | R9 特定方向性无专门断言；左选项卡退场方向未验证 | 同 R8：2.1 按 R9 原文设计退场方向+逐帧验证 |
| R10 | 运动物理=快→减速→停→过冲回退（回弹） | **已实现** | D2：instruction_check #2 过冲回弹 OutBack stagger+Overshop 件+AnimationKitTests；B：Overshoot 0.94→1.03→1/300ms | 物理曲线无量化实测（AnimationFrameSampler 无公开采样数据）；easing 与文档 BackEase 表述差（B） | 日间体感复验；曲线量化（采样数据公开） |
| R11 | 配色活跃、轻松、轻盈 | **已实现** | D2：contrast_real t62（WCAG 实算全 token 合格，textPrimary on Canvas 16.03；误配白字 1.68 FAIL 已全局杜绝）+instruction_check #4 ✅ ThemeService Light；B：25 令牌双模式；用户亲定默认 Light | 主观品质无截图视觉证据（shots/ 零可用）；讨论组 3/3 PASS 未明确对照 R11 | 保持；2.1 新组件一律接令牌 |
| R12 | 主页默认游戏卡：i 名 ii 图标在上 iii 开始 iv 下载mod 通道+空态提示 | **已实现（规格偏差 6）** | wave2b：SphereHomePage.xaml 内嵌左列 LeftTabStrip 独立 Border（符合 §2.9"独立卡"）；i 名 TitleText 36-39（DefaultGameTitle）+ii 图标 IconImage 44-45 真源 Steam CDN header 图（VM 104-110，cdn.cloudflare.steamstatic.com/steam/apps/{id}/header.jpg=口径漂移已澄清）+iii 开始 StartButton 54-58 steam://run/{appid} 未绑定禁用（死钮整改在位）+iv 下载mod 59-63→GameSelect；空态 EmptyHint 47-51 灰字+点击跳设置 | **6 处 §2.9 偏差**：①图标位置规格"名上方 8px"实装名**下方**（Row0=名/Row1=图标，VM 注释自称"上"与 XAML 矛盾）；②尺寸规格 48×48 实装 64×64；③文案规格"开始"实装"开始游戏"；④hover scale 1.1/150ms 无触发器证据；⑤下载mod 规格=link.default+联想预填，实装普通 Button 无预填（契约 id _DownloadModButton vs 规格 _DownloadModLink）；⑥整卡可点规格实装仅文字可点；+Z-order 疑点（EmptyHint 与图标同 Row 叠放=空态文案压图标框）；**wave2c-1 判定=唯一关键缺口（遗留）**：图标三偏差待读 v8/v9 轮 `e2e_shots/01_home_sphere_182753.png`/`01_home_sphere_183937.png` 绑定态截图——01-04 批次已读但未含可判定 Z-order/图标位的绑定态主页证据，读图纪律条款 3 失败项集中区见 `shots_unreadable/` 同款处置（待日间重读或用户实机） | 2.1：六偏差对照 §2.9 回归（图标位置/尺寸/文案/链接钮/整卡可点）+截图复核 Z-order+契约 id 后缀对齐；R12 图标口径漂移已结（真源=CDN header 图） |
| R13 | gui 边缘圆弧连接 | **部分** | D2：instruction_check #6 ✅ Radius 令牌 4/6/6/8 t53+卡片/按钮/提示卡 CornerRadius 全令牌化声明；B 实证：**SwdmCard 硬编码 CornerRadius 5 零消费**（令牌-消费断裂） | 消费有实证缺口（B 与 instruction_check 声明矛盾——令牌化声明 vs SwdmCard 硬编码事实）；全量组件消费审计未覆盖；**wave2c-2 判定=不可判**：视觉引擎明确无法从截图量化圆角像素值——按 §4.1 条款 4 保持"部分"（视觉口径不可判≠否定，文本证据债#3 仍在） | 2.1 清债：SwdmCard 等改绑令牌+补"标量单源"守护测试（B 债#3） |
| R14 | 球体细则（12+ 子项） | **部分** | D2（instruction_check 13 子项+sphere_framing t71 像素量化）：点线三角面✓、贴图贴边✓、无贴图透明✓、液态玻璃黑底✓(#14000000 0.92)、自转✓(6°/s 待标定)、1/r² 振荡✓、鼠标光源+拖拽惯性✓、hover 放大+点击跳 GameSelect✓、对话泡泡✓；像素量化 45° 亮区半径≈150≈预测 152，右缘 814<890 未裁；**wave2c-1 读图量化（取景口径落定）**：球体 blob bbox x1285-1691 / y605-1009，球心（1490,807)，半径~200-205px，≈0.64W/0.58H，右下完整入画——**t71 构造器几何口径在 e2e_shots 01 主页读图中落定** | **🟡 两子项未做**：透视远暗近亮深度衰减渐变未做；底色换图标虚化后处理未做；**相机盲区**（B 实证+D2 印证：ApplyCameraTransform 逐帧覆盖 t71 常量，sphere_framing 像素量化验证断层）；截图零可用；贴图贴边无量化 | 相机白天 SphereCapture 动态核对；两 🟡 子项 2.1 补；贴边量化 |
| R15 | 切换钮在上部选项卡中部+切换时球体透视后移虚化消失+左选项卡文字先左移虚化再左拉消失 | **部分+未实现混合** | D2：instruction_check #7-13 末行 ❌（切页编排终值待对齐排 D5.20）；t62 部分接线（贴图命令→前进三相 LeftTabStrip+SphereHostControl）；切换钮=左侧选项卡条（D2 记录） | **球体透视后移虚化消失=无任何实现/接线记录（未实现）**；左侧选项卡存在（修正早前误判）但其文字退场方向未验证；"上部选项卡中部"布局与 2.0 IA 属设计分歧点（需裁决） | 2.1 接线球体退场相+按 R15 原文设计；位置布局分歧讨论组裁决 |
| R16 | 所有按钮（含次级页面）全测试、都要有反馈、都要截图 | **部分** | D2：button_sweep 217×8 全量扫描（真实 App 启动+逐页 Invoke+UIA 树转储 8 次落盘；窗口 9+主页 3+浏览 7+详情 3+下载行+库 4+设置+游戏选择全表，本轮修 3 死钮缺陷）；e2e 物理七通+每步截图 01-07.png 落 e2e_shots/；DeadButton 回归守护；**wave2c-1/2**：e2e_shots 01-04 全部读图采信+05/06/07 共 19 张全部读取成功（零返妄） | **截图维度严重不足**：button_sweep=树转储文本口径非每钮截图；shots/ 5 张零可用→存量截图实际不可验证（失败副本+清单集中 `shots_unreadable/`，见 §4.1）；**wave2c-2 读图结果**：10/10 下载行零行级按钮可见+详情页底栏被截图裁切不可判定→**维持"部分"含原因**（截图按 1707×1067 全桌面捕获，行级按钮/粘性底栏无法从截图量化，文本证据 downloadBtn 429,715,125×42）；次级页行级操作=单测非物理；真实用户端最终证据待用户实机复跑（**D-10 实证**：MainWindow.xaml:132-135 Content="Mod 详情（示例）"仍在生产主导航条与主功能钮同排，与 visual_system_2.0.md line 394"示例页降为次级"裁决冲突=2.1 移除或降级；附带 MainShellViewModel.cs:28 陈旧注释） | wave2c 补读 e2e_shots；2.1 新页 button_sweep 扩展含每钮截图；行级操作物理实测；D-10 讨论组复核。**截图 fallback 条款（lead 定）**：wave2 仍不可读→白天单张复测（21:50 曾可读=间歇性）；仍不可读→入"弯路嫌疑"清单+R16 验收补充判据=**几何量化（UIA 树转储/像素断言）+用户真机抽查**，不因此卡住计划 |

**判定汇总（终判 v0.7 · 2026-10-09 · 收口承接者）**：已实现=**6**（R1/R3/R6/R10/R11/R12——R1/R3 含瑕疵注记按 wave2c-1/2 维持；R12 附 6 处 §2.9 规格偏差，属"功能已实现、规格未对齐"）；部分=**9**（R2/R4/R5/R7/R8/R9/R13/R14/R16——R13=视觉引擎不可判按 §4.1 条款 4 保持；R2/R16 无升级证据含原因）；未验证=0；未实现=**1**（R15 球后移虚化相）。wave2b 代码定点已吸收（R4 空壳选择器/R2 ModListItem 零宿主/R12 六偏差/D-10 实证）；**wave2c-1/2 读图证据已吸收**（e2e_shots 01-04 全部采信+05/06/07 共 19 张零返妄，R14 取景口径落定、R1/R3 复核、R2/R13/R16 维持）；E1 重跑成果=`gui_pcl2_ref.md`（PCL2 动画与过渡系统参考档，A1 E2 整理+A2 五项补做+A3 可迁移清单 M1-M12，参数全标须实测重标定）。

**§4.1 截图证据链状态（D2 实测，弯路嫌疑）**：docs/process/shots/ 5 张 read_image **零可用**——2 张引擎失败（t62_light_home/sphere_framing_day_1629）+3 张返回与预期完全不符内容（sphere_framing_day_1607 返"Necron Warrior 游戏画面"、1922 返"Steam 秋季特卖"、detail_sticky_1719 返"DSH Desktop 侧边栏"）。与 21:50 captain 单张验证可读（sphere_framing_day_1922 球体读出）**矛盾**=modlens 引擎间歇返妄/失败，或沙箱无桌面合成致截图 z-order 遮挡错位（instruction_check t62 同族记录+HANDOVER §8.4"读图全不可用"旧记录）。处置：R 判定降级"仅文本证据"（D2 已降）；**用户读图纪律 2026-10-09（5 条，最高优先级）**：①测试时读图/截图优先级最高（文本定位易错，读图反映真实）；②读图引擎无效时**多试几遍**（间歇性，往往超限/网络）；③实在读不出→集中放独立文件夹+报告写明位置（用户亲自告知问题）；④所有涉及 GUI 外观处必须经读图引擎或用户验证；⑤读图提示词统一加"真实地客观地判断美观性；写出改进方向"。落地：shots/ 5 张失败项副本集中至 **`takeover_2.1/shots_unreadable/`**（清单 README 含每张结果/关联 R/21:50 备注，原件保留 shots/）；**e2e_shots 批次可读**（wave2c/04 浏览页与 e2e STEP3 场景相符：未绑定/筛选 30/30/真实条目 xdReanimsBase）→ 间歇性/批次相关结论成立；**wave2c-1/2 已回收吸收（见下状态表）**；视觉相关 R 判定已据此升级终判 v0.7——R1/R3/R14 已升级（R14 取景落定），R11/R12/R13/R16 剩余视觉项按条款 4 保持（遗留缺口见 §4.2）。R16 截图 fallback 条款（lead 定）不变：仍不可读→白天单张复测→弯路嫌疑清单+几何量化+用户真机抽查，不卡计划。

**wave2c 读图证据状态表（2026-10-09 收口承接者录入 · 终判 v0.7 输入）**：

- **批次路径确认**：e2e_shots 实际位置经 glob 确认=`swdm2/tests/UiTestsDriver/bin/Debug/net8.0-windows/e2e_shots/`（多轮 01-07 序列，含 v8 轮 172546-1739xx、v9 轮 182753-184957；gui.md 早期"e2e_shots/ 6-7 张"口径=旧数，实存 53 张分轮次）
- **wave2c-1（e2e_shots 01-04 全部读图采信）**：R1/R3 维持**已实现**（含瑕疵注记）；R2/R13/R16 维持**部分**（含原因）；**R14 取景口径=t71 构造器几何落定**（球体 blob bbox x1285-1691/y605-1009，球心（1490,807)，半径~200-205px，≈0.64W/0.58H 右下完整入画）；**R12 图标三偏差待 v8/v9 轮 01_home_sphere_182753/183937 绑定态截图=唯一关键缺口**（标注为遗留，见 §4.2-1）
- **wave2c-2（05_detail×9 / 06_download_row×6 / 07_download_state×4 共 19 张）**：**全部读取成功**，4 张经 2-3 次重试（引擎间歇超时，多试即过=条款 2 验证），**零返妄**。判定：R1 **已实现**（v9 真名 xdReanimsBase+三重诚实来源标注）；R3 维持**已实现**（瑕疵=行内标题与状态文本无分隔）；R13 **不可判**（视觉引擎明确无法从截图量化圆角，按条款 4 保持部分）；R2 **无升级证据**（详情页无封面无占位，关键证据在 04 浏览页批次）；R16 维持**部分**（10/10 下载行零行级按钮可见+详情页底栏被裁切）。几何补充：全部 1707×1067 全桌面捕获，缩略图/粘性底栏无法从截图量化（文本证据 downloadBtn 429,715,125×42）
- **shots_unreadable/**（用户纪律条款 3 落地处）：5 张失败副本（t62_light_home/sphere_framing_day_1607/1629/1922/detail_sticky_1719）+ 每张结果/关联 R/21:50 备注 README——**wave2c 后处置不变**：待白天交互桌面多遍重试，仍不可读→报告写明路径交用户
- **读图提示词合规**：wave2c 两批均含"真实地客观地判断美观性；写出改进方向"统一提示词（用户 2026-10-09 纪律条款 5）

**§4.2 遗留缺口显式清单（终判 v0.7 后仍开放；按用户读图纪律处置）**：
1. **R12 图标三偏差**（图标位置/尺寸/hover Z-order）待 v8/v9 轮 `e2e_shots/01_home_sphere_182753.png`+`01_home_sphere_183937.png` **绑定态**截图=唯一关键缺口——01-04 批次已读未含可判定证据；处置=日间重读或用户实机抽查（失败项集中区 `shots_unreadable/` 同款流程）
2. **R13 圆角令牌消费**=视觉引擎明确无法从截图量化圆角→按 §4.1 条款 4 保持"部分"（文本证据债#3/SwdmCard 硬编码 5 仍在，2.1 改绑 swdm-Radius 时一并用代码审计闭环）
3. **R15 球体透视后移虚化**=仍判**未实现**（无任何实现/接线记录；PageTransitionOrchestrator 四相在位但 SphereProfile 未接线=D-08/债#1；2.1 接线球体退场相+按 R15 原文设计）
4. R2 浏览页缩略图实际渲染证据在 04 批次未产出（详情页无封面无占位已证）——2.1 真实条目走一次+截图补
5. R5 快切/R7-R9 过场方向性=物理/逐帧验证待日间（读图不可证无录屏；PCL2 参数输入已备=gui_pcl2_ref.md §2.1/A3 M1-M2、M11-M12）

**代码证据更新（A/B 已回收 · 截至当前判定输入；D2/wave2 补截图与实测）**：
- R5 顶栏快切=t67 代码实证（WorkshopBrowsePage 顶栏 switchGame→GameSelect，不退出页面）→ 倾向**已实现**
- R10 Overshoot 件存在（0.94→1.03→1/300ms）→ 倾向**已实现（部分：easing 用 QuinticEase 非文档 BackEase）**
- R11 Light 薄荷清晨=已实现（25 令牌双模式+WCAG 实算）；**"8 级色阶"断言不成立**（实 6 级 surface/4 档 z 轴）→ 按 6 级口径录入
- R13 圆弧=**部分**（swdm-Radius* 令牌存在 4/6/6/8 但零控件消费，SwdmCard 硬编码 5）
- R14 球体=**部分/未验证**：几何/材质/光源/拖拽/悬停/物理/对话泡泡机制齐全（B）；但相机取景被 ApplyCameraTransform 逐帧覆盖（t71 取景仅构造器成立）+ 无贴图处液态玻璃=宿主页承载（待截图核对）+ "贴图悬停放大+点击跳 mod 选择页+背景填充虚化图标"的视觉呈现待截图验证
- R15 切换钮位置+球体透视后移虚化=**部分**：PageTransitionOrchestrator 四相在位但 SphereProfile **未接线**（球体退场剖面=起点值待重标定，D-08）；"左选项卡文字先左移虚化"待 wave2 逐帧核对
- R16 button_sweep 217×8 在位（qa 域）+ GoBackDeadButton 死钮回归在位（仅返回键一条链）；**A 发现 D-10**：导航条常驻「Mod 详情（示例）」=示例入口进生产导航，与"非必要不添加/死按键禁止"纪律的边界待讨论组复核（功能真实）
- R1 新手旅程=**部分**：可达性链完整（首页→选择→确认→详情）+ 死钮修复在位；"确认选择无响应"当年罪状在 2.0 的等价点=GameSelect 确认流（sysfeat 域报告：确认流不 Bind 默认游戏=IA 断点实锤）；每步反馈+物理实测证据待 D2/e2e 交叉
- R2/R3/R4 待 D2+wave2（R4 数据侧已对齐 §4.0；R2 工坊缩略图槽位机制=WorkshopBrowsePage 有 HasPreview 占位，图片链路 CDN 事实见 §5.5）
- R7/R8/R9 过场=**部分**：PageBase 交错进入+PageTransitionOrchestrator 110/30ms 在位；用户原文"从上到下渲染+半透明→凝实+拉抽屉下拉/左拉/右拉"的具体过场语言是否逐条落地，**待 wave2 逐帧核对**（参数 110/30 全族自标"PCL2 起点值待重标定"=D-08）
- R12 主页默认游戏卡=**部分**：P1 有「下载 mod」钮+空态「无默认游戏，前往设置」（iv 通道+空态提示 ✓）；DefaultGameCard/StartGame=steam://run/{appid} 在位（sysfeat 报告 R12 有 VM 雏形）；i/ii/iii 视觉布局待截图核对
- **外部佐证（C 研究已回收，详见 gui_research_c.md）**：R7/R8/R9/R10/R11 的国际通用区间佐证——项目 90/150/200/250/300 动效谱系完全落在 ui-skills/SmoothUI/DCS/NN/g 的通用区间（D1，"已对齐"）；R7 动画评审话术=反馈四职能（确认/定位/注意/连续，D2）；R10 回弹=motion.spring 已在谱系（C3 收藏回弹同机制）；R11 薄荷清晨 21 令牌+WCAG 实算与"活跃轻松轻盈"相容（A7）；R16 与"每样东西都要有用途"（D7）外部方法论同源。
- **外部佐证（research digest_C 已读，A/B 级证据）**：R12/R14/R15 的同构样本——Prism per-instance 分区=游戏下级分区最同构样本（R12 默认游戏卡的"开始/下载mod"通道即对象主页的主操作）；球体=L0 对象选择器"贴面聚焦=预览态、确认=进入"有 Steam 库单击直达+Playnite 选中即显双背书（R14 交互语义）；返回路径"回游戏主页+回球体"两级有效返回（R15 切换语义）；价格字段黄金集 obj.deal.flag(H/N/S)+四件套卡片（R-价格）。注意：**130ms/30ms 过场参数须 2.1 新栈实测重标定**（PCL2 参数谱系部分源自 1.x 栈，联动 R7/R8/R9 口径）。

## §5 遗留问题与技术债（【待 A/B 补充】）

- 5.1 ZZChrome/ZZNavigation/Feature 三族驱动环境门（**A 已收齐事实，非阻塞可选排查**）：UiTestsDriver 进程内 XamlParseException（TitleButtonHover 解析）=A/B 实证预存，**产品实机正常**（2.0.2 桌面启动存活）。四条驱动 vs 产品环境差异（A 静态实证）：①驱动裸 `new Application()` 缺 Light.xaml+缺 App.xaml:18-20 两转换器（swdm-BoolToVisibility/Inverse）；②ZZChrome 用 XamlReader 运行时解析 vs 产品编译期 BAML；③驱动 STA 不跑 Dispatcher 帧（DispatcherTimer 不 tick，时序类断言不可达）；④单进程跨测试类共享 Application/静态状态。与 5.4 债 D-04（StaticResource 转换器硬依赖 App.xaml）同根。白天可用 `dotnet run --project tests/UiTestsDriver -- <类型前缀>` 定向复验。不修复不复现（遵命）。
- 5.2 测试归属歧义（报 captain 裁决，不自行认领）：ModDetail/、StickyDownloadBar 类测试是控件行为（gui 域）还是 VM 逻辑（sysfeat 域）；Downloads/、GameSelect/、Settings/、Library/、Feature/、Sweep/ 等 UiTests 子目录的域归属。
- 5.3 文档过期项：交接报告 origin/main 值（§2）。
- 5.4 **技术债合并表（A 的 D-01..D-10 + B 的 10 条，去重归并；证据 file:line 见归档全文）**：
  1. **HomeSphere 相机取景失效**（B 债#1，R14/R15 关键）：`HomeSphereControl.xaml.cs:341-350` ApplyCameraTransform 每帧覆盖 t71 取景常量（CameraDistance=4.6 轨道相机）；构造器常量（:94-97）成死代码；SphereCameraFramingTests 复制常量=双真源漂移风险+不覆盖运行期。**白天用 SphereCapture 或代码轨道核对**（动态验证未做）。
  2. **球体绕过令牌系统**（B 债#2）：`HomeSphereControl.xaml.cs:104/110/190/238` 光源 #3ED598、AmbientLight、线框/占位材质 FromScRgb 全部硬编码→主题切换不作用于球体；NoHardcodedColorTests 只扫 XAML 不扫 .cs=守护盲区。
  3. **死令牌+硬编码标量**（B 债#3，R13 关键）：SwdmCard.xaml:15/24 硬编码 CornerRadius 5/BlurRadius 6→14/ShadowDepth 2→5；`swdm-ShadowBlurRadius=3`、`swdm-RadiusSm/Md/Lg` 零消费者；Common.xaml:8"标量单源"约束零测试守护。
  4. **全链参数待重标定未闭环**（B 债#4+A D-08，R7/R8/R9/R15 关键）：Common.xaml 全族动画标量、PageNavigationService/PageBase 时序（110/30 等）=PCL2 起点值注释自标待重标定，无 D5.x 回写证据；SphereProfile 过场剖面未接线（PageTransitionOrchestrator.cs:191）。
  5. **孤立页 Ui/Pages/Download/DownloadPage**（A D-01）：零导航入口（所有 Navigate 指向 Views/DownloadsPage）；D5.7 完整版悬挂，与 D3.5b 骨架页功能重叠、AutomationId 前缀相同。
  6. **主题盲页+英文按钮**（A D-02）：Views/DownloadsPage 零主题令牌（与 t62 中文统一矛盾）。
  7. **弹窗零主题**（A D-03）：DownloadCompleteDialog、SteamGuardDialog 未接令牌。
  8. **StaticResource 转换器硬依赖**（A D-04，与 5.1 环境门同根）：LibraryPage.xaml:33/59/103、ModDetailPage.xaml:53 缺页面级回退注册。
  9. **命名空间断裂**（A D-05）：PageTransitionOrchestrator 在 Navigation/ 但命名空间 Swdm2.App.Ui.Navigation。
  10. **死代码**（A D-06）：CustomChromeFallback 零调用（有意保留 fallback，handover 描述需修正=§2 差异②）。
  11. **死元素**（A D-07）：ModDetailPage.xaml:151-153 重复评论 ListBox（无模板死元素）。
  12. **导航层资源耦合**（A D-09）：FindResource(swdm-Motion*) 硬依赖宿主资源上下文。
  13. **示例入口常驻导航条**（A D-10，R16 边界）：「Mod 详情（示例）」进生产导航（功能真实，语义是示例）——待讨论组复核。
  14. **主题持久化未证实**（B 债#5）：ThemeService.cs:16 自述持久化/系统跟随延后；SettingsPage 即时预览在位，保存逻辑跨域未读。
  15. **默认主题初始态闪烁风险**（B 债#6）：SettingsPageViewModel.cs:39 默认 `_theme=Dark` vs ThemeService 默认 Light（依赖构造顺序）。
  16. **曲线近似债**（B 债#7/#8）：SmoothScrollViewer PCL2 OutFluent(6)→QuinticEase（无初速度项）近似；ModListItem PlayCheckGrow Width 0→2→5 近似"双段生长"。
  17. **跨域测试交错**（B 债#9）：A5 TitleButtonHover 在 Ui/Chrome（本域边界外），其常量由本域 AnimationKitTests 守护——边界清楚但交错。
- 5.5 图片链路 CDN 事实（captain 22:5x 指派，**A/B 均已回收可结**）：shared.akamai 优选在 SteamHttpClientFactory（steam-net 域）无实现=弯路嫌疑成立；**App 层盘点（A+B）未发现任何 CDN 优选/回退实现**——球体贴图走 ImageBrush 首瓦片（KISS 单图起点），工坊条目缩略图走常规图片链路（R2 有 HasPreview 占位槽位机制）。结论：R2 缩略图的 CDN 优化属 2.1 新增项（非存量债务），白天网络条件好时换源复验 shared.akamai 端点可达性（steam-net 域）。

## §6 GUI 域 2.1 开发计划草案（任务拆分 · 每条含验收判据+验证方式+跨域依赖）

> 大方向（DEV_PLAN 四支柱 + R1-R16 审计）：① 游戏为中心 IA 重构；② 价格模块（ITAD/LLM 双渠道+诚实标注）；③ 新闻模块（列表+详情+收藏）；④ UI 舒适交互；⑤ R 差距补齐。本节为 GUI 域切片。C 研究结论已吸收（下引条目均出自 gui_research_c.md）。

**6.1 IA 重构 · 线框级方案（本轮交付文字线框，不画 XAML）**

吸收 research digest_C（同构样本矩阵 M1-M7/P1-P6 + WPF 实现抉择，A/B 级证据为主）与 C 研究（12 条上下文壳风险）。

- **层级线框**：
  - **L0 球体=对象选择器**（SphereHomePage）：贴面聚焦=预览态、确认=进入游戏主页——**不加预览页**（Steam 库单击直达 + Playnite Details 选中即显双样本背书；M5 悬停预览模式去重，利精简）。
  - **L1 游戏主页=二级主页**承载分区（Prism per-instance 分区=最同构样本）：工坊/新闻/价格=L1 内 tabs/横条分区，**挂 GameId 参数化页面，不上全局导航**（分区挂在被选中的游戏对象上，而非全局导航上）。
  - **全局区**=下载/库/设置常驻侧栏/顶栏（Epic 侧栏/Big Picture 顶栏同构）：沿用现有页面集合，勿扩。
  - **主路径基线**：选游戏 1 步（球体确认）→ 游戏主页 1 步 → 分区切换 0 步（主页内）=**最短 2 步达工坊**。
- **实现抉择取向（digest_C §5.1 + C 研究互证）**：
  - 抉择 A（导航）：**单 NavigationService + GameId 参数化页面** > 嵌套 Frame/区域导航——复用 PageNavigationService+PageTransitionOrchestrator（130ms 交换+30ms 进入过场直接复用于球体→游戏主页），无嵌套历史栈复杂度；Prism"对象作用域分区"语义由 GameId 参数化表达。
  - 抉择 B（分区承载）：**ContentControl + 分区按钮组** > TabControl——贴自绘体系（SwdmCard/Overshoot/StaggeredEntrance），动画可控，免重写 TabControl 模板。
  - 抉择 C（返回路径）：每分区页统一 **"回游戏主页"+"回球体"两级有效返回** + 球体常驻快捷键——用户 2026-10-04 按键有效性纪律在 IA 的落地（digest_C 抉择 C 同取向）。
- **架构契约级风险（C 研究 12 条风险清单，详见 gui_research_c.md §4；下述四条须进 DEV_PLAN 架构契约而非 UI 微调）**：
  1. **返回栈区域语义**：切换当前游戏=清空游戏分区栈、保留全局区（下载/库/设置）栈，或双栈结构（全局栈+游戏栈，切换=重置游戏栈）——否则 GoBack 回到旧游戏分区页=幽灵上下文灾难（风险 R2/R10）。
  2. **分区缓存失效契约**：CurrentGame 变更=工坊/新闻/价格缓存失效事件；分区页进入时校验数据所属游戏 id，不符即重载+StaggeredEntrance——否则显示前一款游戏内容（最危险隐蔽 bug，风险 R5）。
  3. **在途请求取消契约**：迁移搜索联想的 Interlocked 在途取消令牌到价格/新闻加载；回调前校验游戏 id——否则回调写回旧上下文（风险 R6）。
  4. **NoSecondCurrentGame 断言**：GUI 层禁止自持第二份当前游戏状态，统一由 core 会话原语（CurrentGame）驱动，各处单向订阅（风险 R4/R12，列代码评审禁止项+可写守护断言测试）。
- 下载队列归属：全局（IDM 体感核心），切换游戏不得过滤丢失任务行；下载页"全部/当前游戏"筛选默认全部；任务行带游戏名副标题（风险 R3）。
- **结构同构**：PCL2 `Pages/PageDownload/Comp/` 式"页面+页面内组件"拆分 ≈ SWDM `Ui/Pages`+`Ui/Controls` 现状——**无需结构改造**，新增 GameHubPage+分区组件即可。
- 验收判据：【待成稿——含：每个入口 ≤2 次点击到达任一分区；切换游戏零幽灵上下文（GoBack 回到同区有效页）；每个分区页两级返回键真实有效】
- 验证方式：XAML 静态断言+逻辑测试（夜间）→ 日间 FlaUI/UIA → 物理输入实测（发布门）；NoSecondCurrentGame 断言测试。
- **待重标定（经验复验纪律）**：球体→游戏主页过场是否沿用 130ms/30ms——PCL2 参数谱系部分来自 1.x 栈经验，2.1 落地前须新栈实测（联动 §4 R7/R8/R9 判定口径）。
- 跨域依赖：core 会话原语（CurrentGame 状态）+ sysfeat VM 状态机。

**6.2 新闻模块（列表页+详情阅读+收藏）**
- **信息层级（C 研究定稿，详见 gui_research_c.md §3）**：列表卡=封面 16:9 锚点（懒加载+fallback，C6）+右上收藏星标（悬停淡入、warning.500 选中、motion.spring 300ms 回弹，C3）；标题 title 15/600 单行省略；摘要 body 12 两行截断；元数据行=来源 link.default 11+相对时间 tertiary。详情=返回箭头+来源页名→title_lg 18/700→元信息行→封面大图→正文（13px+行高 1.5-1.6，**参数待实测标定** C8）→底部固定收藏/返回操作栏（复用 ModDetail 粘性底部栏 84ea955 模式，按钮阅读态全程有效）。
- **加载与分页**：首屏 20 条+日期分组+"加载更多"按钮（**不采用无限滚动**——NN/g 有界内容流+VSP 页脚可达性双重理由，C4）；骨架=42px 行轮廓+封面轮廓（A6）；空/错态=指引文案+具体原因+重试（A4/A5 同款，接入 PageBase 状态机，D6）。
- **收藏全局性**：收藏=全局集合+来源游戏标签（C9，避免分区私有变死数据），库内可按游戏筛选——跨域依赖 sysfeat/Library。
- **页面骨架与接入点（A 盘点）**：WorkshopBrowsePage 是新闻列表页最佳模板（ListBox+VSP 虚拟化+SmoothScrollAttach+搜索/筛选/分页栏+示例/错误双横幅+空态封面槽位 HasPreview+条目双动作钮+页面级转换器注册防驱动崩）≈**70-80% 可照抄**；详情页复用 ModDetailPage 骨架（ScrollViewer 长文+来源标注+粘性底部操作栏改「收藏/打开原文」）。接入=MainShellViewModel 加一个 NavigateNewsCommand（与现 8 个工厂闭包同模式）+导航条 StackPanel 加 `MainShell_Nav_NewsButton`（契约 id 规范现成），成本≈1 命令+1 按钮+2 新页；IA 重构后该钮下沉到游戏分区 tabs（与 Prism 同构结论兼容）。详情进入复用 SphereHomePage.OnGameTileClicked 接线范例（StartForward 四相→450ms→SwapDirect，失败降级 Navigate）。
- **收藏机制**：DefaultGameService（默认游戏绑定/持久化）是全局收藏集合现成模式（Load/Save+即时响应）；Browse VM 加载状态机/错误映射/防抖在途取消可直接映射。
- **红线**：新页用转换器务必做页面级注册（避债#8）；颜色一律 swdm-*（避债#6）；收藏/筛选/详情返回钮接入 GoBackDeadButton 同款 InvalidateRequerySuggested 纪律+ButtonSweep 覆盖（用户按键有效性纪律）。
- 跨域依赖：新闻数据源（Steam 社区新闻抓取=steam-net 域，ISteamNews 匿名 200 实测零账号；VM=sysfeat 域或新域，captain 裁决）；收藏持久化（sysfeat/Library，须先统一 config.json 单写者 merge 语义——sysfeat 域报告的 latent bug：DefaultGameService 与 SettingsPageVM 互不 merge 全量重写）。

**6.3 价格模块 UI**
- **诚实标注三级阶梯（C 研究定稿，详见 gui_research_c.md §2；视觉权重=证据强度）**：实证（ITAD API 直返）=正常卡片现价 title_lg 18/600+划线原价+折扣胶囊+`IsThereAnyDeal` 徽章（B1/B5）；中（LLM 结构化可交叉验证）=次级卡片 title 15+warning 描边+`AI 检索·待核验` 徽章；低（LLM 自由文本/无来源/验证失败）=纯文本行"约 ¥29"+虚线+Tooltip 声明，**禁止史低徽章/折扣胶囊**（B7）。渠道分区呈现（商店价格区 vs 参考价格区），低置信度数据绝不与实证数据并排同字号混显。
- **时效标注**：`更新于 X`（ITAD）vs `检索于 X`（LLM，文案须区分检索时间≠价格时间）；>24h 整块灰化+刷新按钮（必须真触发重取，按键纪律；与在途取消令牌联动）（B6）。
- **措辞纪律（幻觉防御文案层）**：LLM 数据禁"史低 ¥29/当前售价"确定语气，强制"约/参考价格/请以商店页面为准"；未命中=显式空态+原因+重试，**禁止静默 0/空白假装有数据**（同 EnrichDetailAsync 诚实先例）。
- **涨跌标记**：降价=success.500↓+"降至史低"胶囊（ITAD flag=N）；涨价=warning.500↑；持平=neutral。**红涨绿跌文化直觉冲突须讨论组裁决**（B9，首次出现处一行图例；属参数类经验，小范围用户确认后锁）。
- **搁置项**：价格历史图表（B3，2.1 次要迭代；若做=自绘 Path 优先，见 §6.6）、降价提醒（B8，2.2 议题）。
- **ITAD 渠道设计契约（research digest_C A 级实证，互证本域 C 研究阶梯）**：
  - ToS 四约束（写入设计契约）：①价格分区须挂"数据来自 IsThereAnyDeal"可见标注（与诚实标注纪律完全一致）；②不得改变数据——affiliate tag 不得删、价格不得改，**LLM 字段只能叠加不能替换 ITAD 值**；③可用自有数据扩充但须独立标注来源（LLM 渠道合规依据：LLM 填充字段须独立标注 model+时间+置信，与 ITAD 字段分立）；④不得做出可能被视为与 ITAD 竞争的 App——价格是 mod 工具的附加信息，**若演变为比价工具则越界（弯路嫌疑预警，议题⑦）**。
  - 限流：验证邮箱默认 1000 请求/5min+429 Retry-After，要求实现恰当缓存 → **缓存层必需，TTL 待重标定**（先问"能否更长缓存"再实测：价格分钟级变化对 mod 用户敏感度低）；批量上限 gids-200。
  - 字段黄金集 obj.deal：shop/price/regular/cut/**flag(H=史低/N=新史低/S=店低)**/timestamp/…→ 史低徽章 H/N/S 式（P2 采信，与我域 C 研究 B2 互证）。
  - 价格卡片四件套（Deku 实证，P1 采信）：原价划线+现价+折扣%+史低徽章——与我域 C 研究 B1 一致。
  - SettingsPage（全局）需新增"币种/区服（country）"偏好项（ITAD 按 country 请求）。
  - 去项：多区服/多店比价表（P5，超"现价/史低/价格变化"三字段=弯路嫌疑）；抓 SteamDB 页面作数据源（无官方 API、无授权、结构易变）。
- 跨域依赖：ITAD 公用 API + 本地 LLM 检索（steam-net/sysfeat/core 协同，captain 统筹）。

**6.4 R 差距补齐任务组（§4 终判 v0.7 已成稿，按遗留缺口+判定逐条建任务；PCL2 参数输入=`gui_pcl2_ref.md` A3 可迁移清单 M1-M12）**

**6.5 按键有效性测试矩阵（用户 2026-10-04 纪律；C 研究 D7 外部方法论佐证）**
- 原则：非必要不添加按键；添加的按键在每个页面都必须有作用；死按键禁止交付（"每样东西都要有用途"）。
- 落地：新页面/新入口每个按钮=真实用户端测试用例（日间物理输入）；夜间=逻辑层（command 可达性/binding）兜底；button_sweep 机制扩展覆盖新页（217×8 → 含新闻/价格/游戏壳的新扫描）。
- 反馈分级（C D4/D5）：轻量=就地状态变化（如星标）；下载完成=Hint/系统通知；破坏性确认（清库/删游戏）=Dialog z4；切换游戏不弹 dialog=在途取消+状态机清理。
- 验证方式：物理输入实测+截图举证（read_image）+几何量化断言。

**6.6 UI 舒适交互研究落地（C 可迁移清单 → 任务化）**
- 已对齐项（零成本保持）：动效谱系 90/150/200/250/300（D1 证实落在国际区间）；空/错态具体化（A4/A5）；状态组件复用 PageBase+PageState（D6）；图标+文字导航（D8）。
- 低成本新增：补 swdm-MotionMax（800ms）+">500ms 需理由"两条上限令牌（D1）；FocusVisualStyle 焦点环（A8，stroke.focus=accent.deep）；骨架屏控件（A6，ModListItem 42 行轮廓天然骨架尺寸）。
- **图表呈现取向（research digest_C §5.2，A 级证据）**：价格历史曲线=**自绘 Path/Polyline 优先**（点数几十~几百，零外部依赖、与 Light/Dark/Accent 主题和自绘 Chrome 体系一致）；如需交互缩放/悬停读数再加 LiveCharts2（原生 MVVM）；**ScottPlot 偏重=弯路嫌疑**（为小数据引重库，其官方明示不做 MVVM 绑定+offscreen Bitmap 渲染）。
- 搁置：reduced-motion（D3，WPF 无系统级查询，2.2 议题）；游戏详情覆盖层（A2）。
- 复验项（经验复验纪律）：阅读态字号 13px+行高（C8）；涨跌配色直觉（B9）；白天换源复验三篇关键页原文（aiuxdesign/NN/g/eleken）+补检"Steam 折扣页设计"与"新闻阅读态排版"两主题。

**6.7 建制建议**
- 开发期 dev subagent 拆分（wave2 后定稿，建议 A'=页面/导航/过场、B'=控件/主题/球体，与盘点子域一致以保域知识复利——用户域 owner 稳定规则）。
- 构建/测试类任务一律走 qa 串行窗口或 captain 明确许可（本轮教训：A 的构建指令在串行令前下达，存在 obj 锁假红风险，已承诺其数字不采信）。
- wave 化派活；指令下单时写全（subagent 不可中途追加）；专员失败无收尾=立即重派加固版（D→D2 先例：分批执行+出错立即返回已成结论）。

## §7 待 captain 裁决议题

1. 测试归属歧义（§5.2）。
2. 新闻/价格模块的 VM 与数据服务域归属（sysfeat 或新域）。
3. R 条目"逐字对照"的最终验收口径（R7/R8/R9 动画语言以用户原文为准还是以现 PCL2 式过场为准——影响 6.4 任务量级）。
4. 串行构建窗口的排程与各域构建请求入口。
5. 方案认可 → 2.1 开工 → 完成后自动关机 的触发链确认（用户已授权）。
6. 涨跌配色直觉冲突裁决（B9）与阅读态字号实测排期（C8）。

## §8 附录 · 专员产出索引

- A（页面与导航盘点 030d535f，23:05 回收）：完整报告归档 **`takeover_2.1/gui_inv_a.md`**。关键产出：9 页+3 弹窗清单+导航可达性图（grep 实证）；Chrome=WindowChrome+自绘标题栏+TitleButtonHover（CustomChromeFallback=零调用死代码）；ZZ 环境门四条驱动 vs 产品差异静态实证（**非产品缺陷**）；构建增量 0-0 旁证（`gui_a_build.txt`，不采信为权威门）；handover 两处失实（过场 130ms→实 110ms；Chrome 死代码描述误导）；技术债 D-01..D-10；新闻复用=WorkshopBrowsePage 70-80% 模板+NavigateNewsCommand 接入。
- B（控件/主题/HomeSphere/动画盘点 770df2e5，23:05 回收）：完整报告归档 **`takeover_2.1/gui_inv_b.md`**。关键产出：12 控件+5 HomeSphere 件清单（时长/easing/常量全列）；动画常量集中 Common.xaml:28-49；Light/Dark 各 25 对令牌+ThemeService 机制+NoHardcodedColorTests 三缺口；PCL2 对标逐条量化（90ms ✓/0.07→0.4 ✓/**"8 级色阶"不成立=实 6 级**/A6 圆弧零消费 ✗）；**HomeSphere 相机常量被 ApplyCameraTransform 逐帧覆盖**（t71 取景仅构造器成立=守护盲区）；技术债 10 条；新闻复用令牌组合。
- C（UI 设计模式研究 a48cfb66，22:50 回收）：完整报告归档 **`takeover_2.1/gui_research_c.md`**。关键结论：① 2.1 三模块不需新增设计语言，全部落在薄荷清晨令牌+SwdmCard/ModListItem/Hint/PageState/动画清单地基，与 design_baseline_2.0 九条锁定决策零冲突；② 真正的新工作=诚实标注视觉降级阶梯、返回栈区域语义（R2/R10）、缓存失效契约（R5/R6）→ DEV_PLAN 架构契约级（已入 §6.1）；③ 复验清单：阅读态字号 13px（C8）、涨跌配色直觉（B9）、白天换源复验 3 篇关键页+补检 2 个未获取主题。夜间检索环境事实：bing 全夜 0 结果、tavily 可用、web_fetch 超时=网络降级非内容不存在（已按弯路嫌疑标注）。
- D2（R1-R16 存量证据收集，重派加固版 669bec3e，~23:45 回收）：完整报告归档 **`takeover_2.1/gui_inv_d2.md`**。关键产出：逐 R 过程证据表（e2e_2.0.1 七通一拦物理+button_sweep 217×8+instruction_check 13 子项+sphere_framing 像素量化+contrast_real WCAG）；判定=已实现 6（R1/R3/R6/R10/R11/R12）+部分 8+未验证 1（R4 证据空白）+未实现 1（R15 球后移虚化相）；**shots/ 5 张 read_image 零可用**（2 失败+3 返不可能内容=弯路嫌疑，§4.1）；修正两处：MainShell 导航=**左侧选项卡条**（R8/R9/R15 载体存在）+R12 四槽位证据齐备。已合入矩阵 v0.5。
- wave2a（截图审计 shots/ 批，12cb61f0）：【已回收·吸收】——D2 实测该批 5 张零可用（2 引擎失败+3 返妄），带容错标注返回；失败副本集中 `shots_unreadable/`（README 见 §4.1）
- wave2b（代码定点 R2/R3/R4/R12+D-10，b13e94f7）：【已回收·吸收】——全文归档 `gui_inv_w2b.md`；R4 空壳选择器/R2 ModListItem 零宿主/R12 六偏差/D-10 实证已入矩阵（v0.6 起）
- wave2c（e2e_shots/ 批+读图交叉协议，a18f5b9f）：【已回收·终判吸收】——分两批：wave2c-1（01-04 全部读图采信：R1/R3 维持已实现含瑕疵、R2/R13/R16 维持部分含原因、R14 取景口径 t71 构造器几何落定、R12 图标三偏差待 182753/183937 绑定态截图=遗留缺口）+ wave2c-2（05_detail×9/06_download_row×6/07_download_state×4 共 19 张全部读取成功、4 张经 2-3 次重试、零返妄：R1 已实现 v9 真名闭环、R3 瑕疵=标题与状态文本无分隔、R13 视觉不可判、R2 无升级证据、R16 10/10 下载行零行级按钮）。两批结果入 §4.1 状态表+矩阵行；R16 fallback 条款保留
- **E1 重跑（收口承接者，2026-10-09）**：交付 `takeover_2.1/gui_pcl2_ref.md`（PCL2 动画与过渡系统参考档，只读分析零产品代码）：A1=E2 已交付结论原文整理（交错入场/平滑滚动/加载态/MyImage/卡片阴影/色彩/MyHint/未获取，源码 2.13.1.1 快照只读标记）；A2=E1 缺失补做五项（①PageType/PageSubType 页面进入退场总流程含 110/30ms 源出处与 MyPageLeft/Right 钩子、②抽屉侧栏开合=宽度伸缩 180ms+顶部 toast 弹性入场、③悬停抬升三族=阴影/色阶/气球缩放无 Y 轴位移、④OutBack 15 处清单、⑤缓动函数 10 类含公式与逐帧增量引擎）；A3=可迁移清单 M1-M12（M4 回弹公式/M5 初速度缓动=超越项必做，M7/M8/M9/M12=讨论组裁决，三原则先裁后增）。**全部参数标须实测重标定**（R7/R8/R9/R10/R15 任务输入）
