# PCL2 源码参考 · GUI 动画与过渡系统（2.1 收口承接 · 只读分析）

- **承接者**：gui 域收口承接者（captain 直接派单，全新上下文；gui-lead 会话 auto-review 超限）
- **日期**：2026-10-09
- **源码快照**：`C:\Users\Lenovo\Desktop\程序设计\PCL2_ref\Plain Craft Launcher 2\`（**只读禁改**，2.13.1.1 快照）
- **范围**：A1=E2 已交付结论原文整理（交错入场/平滑滚动/加载态/MyImage/卡片阴影/色彩/MyHint/未获取）；A2=E1 缺失部分补做（传输丢失，重读源码，范围=**动画与过渡系统**：页面切换过渡/抽屉侧栏/悬停抬升/回弹过冲/缓动函数）；A3=2.1 可迁移清单
- **纪律**：全部结论只读分析得出；引用一律标 `文件:行`；**所有数值参数标"须实测重标定"**（经验复验纪律：PCL2 参数移植到 SWDM 新栈 C# WPF+自绘体系前必须重标定）；GUI 外观判定以读图/用户验证为准
- **零产品代码、零 commit**（本轮只产出本文档）

---

## §1 A1：E2 已交付结论原文整理

> 来源标记：**【E2 已交付 · 源码 2.13.1.1 快照 · 只读】**（本节为原文整理收入，未重验；行号供 A2 交叉引用）

### 1.1 交错入场（MyPageRight.vb:392-462）

- 单控件 3 并行动画 = 100ms 透明度（OutFluent）+ 250ms 位移（+5px）+ 350ms 位移（+11px OutBack）；初始上移 16px
- `Delay += 25ms`/控件；退场 70ms/15ms；**无总封顶**
- 白名单 = MyCard / MyHint / MyExtraTextButton / TextBlock / MyTextButton
- MyListItem **零入场动画**（连贯感全部由页面级承载）
- SWDM StaggeredEntrance 25ms/400ms 封顶与之间频，**保留现状**（已对齐判定，不改）

### 1.2 平滑滚动（MyScrollViewer.vb:22-35）

- 300ms `AniEaseOutFluent` = `1-(1-t)^p`，指数 6（SWDM QuinticEase `^5` = 近似债）
- **真差异** = 自研逐帧 + 增量 lambda + RealOffset 标量合并，多次滚轮叠加**不重置**（ModAnimation.vb:805-851, 936）
- WPF Storyboard **不可**中途叠加 delta

### 1.3 加载态

- LoaderWait **400ms 防闪烁门**；MyLoading 镐子循环 350/900/900ms + 百分比文本
- 错误态 = `Ex.GetDisplay` 真实异常摘要 + 红 X OutBack 400ms + Click 重试
- **无骨架屏**（SWDM §6.6 自研增量项）

### 1.4 MyImage

- 7 天 TTL + 稳定哈希键 + NoIcon 占位 + `{Source, FallbackSource}` 顺序回退链 + 非 UI 线程读盘
- **无淡入**（SWDM 建议增量 150-200ms，须与交错封顶叠加实测）

### 1.5 卡片/阴影（MyCard.vb:66-73, 175-187）

- 三层 = MyDropShadow（ShadowRadius 3, Opacity 0.07→0.4 hover 90ms）+ Border `#F5FFFFFF` + Grid
- `CornerRadius=5` 硬编码（SWDM 令牌化 = **R13 超越项**，SwdmCard 改绑 `swdm-Radius`）
- MyDropShadow 自绘 9 切片 + 高斯衰减系数 1/0.74336/0.38053/0.12389/0.02654/0
- 高度动画 4000/5000 px/s + AniEaseOutFluentWithInitial

### 1.6 色彩（ModSecret.vb:55-133）

- HSL **8 档** L=25/45/55/65/80/91/95/97；ColorBrush1-8 + ColorObject1-8 双形式导出
- 运行时重写字典即时传播；**无暗色**

### 1.7 MyHint

- 三档硬编码色 + 3px 左边框 + AniDispose 退场三联（scale -8% + fade + height）

### 1.8 未获取（E2 明示）

- PCL2 **无新闻列表页**（§6.2 无对标证据，SWDM 新闻模块=自研 70-80% 照抄 WorkshopBrowsePage 模板）
- 列表项**行交错**仅 MyPageLeft 70ms 线性分配（详见 §2.1——E2 该处口径偏粗，A2 已细化）

---

## §2 A2：动画与过渡系统补做（E1 丢失重读 · 缩小范围）

> 本节为本轮**重读源码**的一手分析。每条 = `文件:行` + 机制 + 数值 + R 映射（R7 抽屉统一 / R8·R9 切换编排方向性 / R10 回弹过冲 / R15 球体透视后移虚化相机）。**全部参数须实测重标定。**

### 2.1 ① 页面切换过渡（PageSubType / 页面进入退场总流程）

**导航模型**（FormMain.xaml.vb:1164-1231）：

- `PageType` 枚举 10 项 = 5 主页（Launch=0 / Download=1 / Link=2 / Setup=3 / Other=4）+ 5 副页（InstanceSelect=5 / TaskManager=6 / InstanceSetup=7 / ResourceDetail=8 / HelpDetail=9）
- `PageSubType` 枚举（:1210-1231）"其数值必须与 StackPanel 中的下标一致"：Download 6 档（Install=0/Mod=2/Pack=3/DataPack=4/ResourcePack=5/Shader=6）、Setup 4 档、Other 3 档、Instance 5 档、Link 1 档
- `PageStack` List 栈 + `PageStackData`（Page + Additional）+ `PageLast`/`PageCurrent`；返回=PageBack 弹栈或回 Launch

**PageChange 入口**（:1342-1370）：主页面→`PanTitleSelect.Children(Stack)` 的 MyRadioButton `SetChecked(True, True, ...)`；子页面→`FrmXxxLeft.PanItem.Children(SubType)` 的 MyListItem SetChecked（第二参=动画开关）；随后 `PageChangeActual`。

**PageChangeActual**（:1393-1488，包 `AniControlEnabled += 1` 防默认属性变更误触动画）：

1. **子页→子页**（:1407-1411）：标题层 `LabTitleInner` 淡出 130ms → 换字（AaCode 即时）→ 淡入 150ms delay 30ms；PageStack 返回上层 removeAt / 进入深层 insert(0)
2. **主→子页面**（:1423-1433）：`PanTitleMain`（主标题层）淡出 150ms + **X+12px 150ms AniEaseInFluent(Weak)**（左移淡化）→ `PanTitleInner`（子标题层）淡入 150ms delay 200 + X 归零 **350ms delay 200 AniEaseOutBack**（从左拉出带回弹）
3. **PageChangeAnim 页面帧双通道**（:1489-1540）：
   - 退场先于交换：旧左页 `MyPageLeft.TriggerHideAnimation()`（:1499）+ 旧右页 `MyPageRight.PageOnExit()`（:1500）
   - 左右各一条 AniStart（`FrmMain PageChangeLeft` / `FrmMain PageChangeRight`）：AaCode(110ms) 换子 + Opacity=0 → AaCode(30ms, After=True) Opacity=1 + `TriggerShowAnimation()` / `PageOnEnter()`
   - **即 110ms 交换 + 30ms 凝实——SWDM 110/30 口径的源出处**（gui.md §2 差异①的双证之一）
4. **子→主页面 PageChangeExit**（:1544-1561）：`PanTitleInner` 淡出 150ms + **X-18px 150ms AniEaseInFluent**（左拉消失）→ `PanTitleMain` 淡入 150ms delay 200 + X 归零 **350ms delay 200 AniEaseOutBack(Weak)**（右拉出带回弹）

**MyPageRight 状态机**（:173-348）：PageStates = Empty / ContentEnter / ContentStay / ContentExit / LoaderWait / LoaderEnter / LoaderStay / LoaderStayForce / LoaderExit / PageExit。

- `PageOnEnter`（:173-206）按 PageLoader 状态三分流：无加载器/已完成 → ContentEnter 直接入场；**Loading → LoaderWait + 400ms 防闪烁门**（:184，`PageOnLoaderWaitFinished`）；Failed → LoaderEnter 错误态入场
- `PageOnExit`（:212-230）→ PageExit + TriggerExitAnimation；`PageOnForceExit`（:236-249）= swap 时 `AniStop` + 手动 Visibility.Collapsed（动画被强制中止的兜底）
- `PageOnContentExit`（:254-276）：**同一宿主内子页面切换**（进详情等），ContentExit → 重新 PageOnEnter（宿主级复用，不整页重过场）
- 逐项进入 `TriggerEnterAnimation`（:392-428）/ 逐项退出 `TriggerExitAnimation`（:431-462）= §1.1 E2 结论；**A2 补 E2 未记两点**：
  - 进场滚动条 `AaTranslateX` +10→0 350ms AniEaseOutFluent（:422-423）；退场 →+10 90ms AniEaseInFluent（:448-451）——**滚动条以 X 轴位移参与页面过场**
  - 退场期 `Control.IsHitTestVisible = False`（:440），进场还原（:403）——退场动画期防误点（SWDM 死钮纪律同源）

**MyPageLeft 逐项交错**（MyPageLeft.vb:16-83，E2"仅 70ms 线性分配"口径细化）：

- 列表模式（AnimatedControl 非空，:29-57）：元素初始 Opacity=0 + TranslateX(-25)；每项 3 动画=透明度 100ms OutFluent(Weak)（TextBlock 目标 0.6 其余 1）+ X+5 200ms OutFluent + **X+20 300ms OutBack(Weak)**（从 -25 右拉带过冲）；MyListItem 末尾 delay+280 恢复悬停使能；**`Delay += Max(15-Id, 7)*2`**（前几项 30ms 递减、尾项收敛 14ms，无总封顶）
- 退出（:72-82）：每项淡出 50ms + X-6 50ms，**delay = 70/Count × Id**（总铺开 ≈70ms）
- 缩放模式（无 AnimatedControl，:16-28/60-70）：进场 0.96→1 **400ms AniEaseOutBack(2)**（功率 2=自定义强档）+ 淡入 100ms；退场 1→0.95 110ms AniEaseInFluent(Weak) + 淡出 80ms delay 30

**R 映射**：

- **R8**（进详情：左选项卡文字先左移虚化→选项卡向左拉取消失）= PanTitleMain X+12 InFluent 150ms+fade（:1428-1429）+ MyPageLeft 退出 X-6 淡出（:77-78）+ 子→主 PageChangeExit X-18（:1552）
- **R9**（切主页/下载/设置：左选项卡向右拉出+内容上到下）= MyPageLeft 列表 -25→+20 OutBack（:41-45）+ PanTitleInner/PanTitleMain 350ms OutBack（:1431/1554）+ MyPageRight 内容 -16px→+11 OutBack（:411-414）
- **R7**（半透明→凝实）= 30ms 页面级凝实（:1517/1536）+ 100ms 逐控件淡入
- **R15 关联**：切换钮=左侧选项卡条（MainShell 左栏同构），退场方向 = 主层左移、子层右拉——方向性语义见 §3 可迁移清单

**⚠ 须实测重标定**：110/30ms、350ms 标题层、-25/+12/-18 位移量、25ms 与 Max(15-Id,7)*2 交错节奏、400ms 防闪烁门、TextBlock 0.6 目标透明度——全部为 PCL2 栈经验值，SWDM 2.1 落地前按新栈实测（gui.md D-08/债#4 同源）。

### 2.2 ② 抽屉/侧栏开合

**左栏宽度抽屉**（FormMain.xaml.vb:1564-1592 `PanMainLeft_Resize`）：

- 触发门：`|Delta| > 0.1 && AniControlEnabled = 0`（程序自身改宽度不触动画，只走直赋）
- 显示：`RectLeftBackground` 宽度动画 180ms AniEaseOutFluent(**ExtraStrong**) + `RectLeftShadow` 透明度→1 180ms；`IsHitTestVisible` 150ms 后恢复
- 隐藏：宽度→0 同 180ms OutFluent + 阴影淡出
- **机制=宽度伸缩 + 阴影联动，非位移式抽屉**；宽度由 MyPageLeft 实例自决（页面级承载）

**顶部提示抽屉**（ModMain.vb:93-130 `NewHintControl`，非 MyHint 卡片）：

- 入场：X+30 **400ms AniEaseOutElastic(Weak)** + X+20 200ms OutFluent（双段弹性）+ 透明度 100ms；多条堆叠时高度 26 展开 150ms OutFluent
- 背景渐变插值（AaDouble 0.7 权重 250ms delay 100，:114-119）
- 停延 = `(800 + Clamp(len,5,23)×180) × AniSpeed`（:123）
- 退场：X-50 200ms AniEaseInFluent + 淡出 150ms + 收高 -26 100ms OutFluent（:125-129）

**MyHint 卡片退场** = AniDispose 三联（§1.7 E2）；`MyHint_BtnClose` → `Settings.SetSafe` 持久化关闭态（MyHint.xaml.vb:104-107）。

**R 映射**：**R7"拉抽屉"语言 = 水平 X 位移 + 宽度伸缩（180ms ExtraStrong）+ 顶部 toast 弹性入场**。**PCL2 无竖向下拉抽屉组件**——SWDM R7 原文"拉抽屉下拉"若按竖向语义实现须自研（弯路嫌疑：先问"能否复用现有水平抽屉语言"再裁决）。

**⚠ 须实测重标定**：180ms、ExtraStrong 指数 5、弹性双段 400/200ms 与停延系数 180ms/字。

### 2.3 ③ 悬停抬升（MyCard 90ms 已知 · 补其余）

全库 hover 反馈分**三族**（grep IsMouseOver 34 条归并）：

| 组件 | 文件:行 | 机制与数值 | 族 |
|---|---|---|---|
| MyCard | MyCard.vb:66-73,175-187 | 阴影层 Opacity 0.07→0.4 **90ms**（E2 已知） | 阴影 |
| MyButton | MyButton.xaml.vb:72-108 | 边框色 ColorBrush1/2→ColorBrush3，入 **100ms** / 出 **200ms**（AnimationColorIn/Out 常量）；无位移缩放 | 色阶 |
| MyListItem | MyListItem.xaml.vb:546-606 | 悬停 120ms：背景气球 RectBack 淡入+色 ColorBg1 + ScaleTransform 0.75→1（120×1.6=192ms OutFluent）；行内按钮组 ButtonStack 淡入（时长×0.7 延时×0.3）+ 右 padding 展开至 `5+25×按钮数`；离开 180ms；按下 0.98 缩放+ColorBrush6 | 气球+缩放 |
| MyIconButton | MyIconButton.xaml.vb:77 | scale→1.05 **250ms AniEaseOutBack(Weak)**（悬停带回弹过冲） | 缩放回弹 |
| MyExtraButton | MyExtraButton.xaml.vb:63,138,149 | 入场 0.7→1 500ms delay 60 OutBack(Weak)；PanScale 300ms OutBack | 缩放回弹 |
| MyExtraTextButton | MyExtraTextButton.xaml.vb:67,106,114 | 0.15→1 400ms delay 50 OutBack；展开 300ms OutBack | 缩放回弹 |
| MyCheckBox | MyCheckBox.xaml.vb:72-89 | 勾选标 ScaleTransform OutBack（AnimationTimeOfCheck×2 delay ×0.7）+ 边框色 hover→ColorBrush3 | 色阶+回弹 |
| MyRadioBox | MyRadioBox.xaml.vb:108-115 | 边圈 AaScale OutBack + 圆点 9px OutBack(Weak) ×2.6 时长 | 色阶+回弹 |
| MyListItem 勾选 | MyListItem.xaml.vb:443 / MyLocalModItem.xaml.vb:177 | RectCheck 高度 Delta×0.6 300ms OutBack(Weak) | 回弹 |
| MyScrollBar/MyComboBox/MyComboBoxItem/MyMenuItem/MyTextBox/MyTextButton/MySlider/MyRadioButton（导航项） | 各 :23-130 | 纯色阶切换（ColorBrushN 档），100-200ms | 色阶 |

**关键结论**：PCL2 全库 **无 Y 轴位移式悬停抬升**——hover 抬升 = 阴影 α（MyCard）+ 背景气球/微缩放（MyListItem/IconButton）。SWDM SwdmCard 现状（色/箭头/阴影 α 0.07→0.4/BlurRadius 6→14，90ms）**与此同源**，竖向 lift 非对标项。

**⚠ 须实测重标定**：90/100/120/180/192/200/250ms 与 1.05/0.98/0.75 缩放比；MyListItem padding 展开系数 25px/按钮。

### 2.4 ④ 回弹过冲 OutBack 出现处清单

全库 grep（OutBack/InBack/OutElastic/InElastic 共 40 命中，去重归并 15 处）：

**页面级（4 处）**：

- FormMain.xaml.vb:1431 子标题拉入 350ms **OutBack**
- FormMain.xaml.vb:1554 主标题拉回 350ms OutBack(**Weak**)
- MyPageLeft.vb:25 左页缩放进场 400ms OutBack(**2**) / MyPageLeft.vb:45 列表项 X+20 300ms OutBack(Weak)
- MyPageRight.vb:414 内容 Y+11 350ms **OutBack**（E2 交错入场三联之一）

**弹窗与登录页（4 处，同模板）**：MyMsgInput.xaml.vb:45 / MyMsgSelect.xaml.vb:52 / MyMsgText.xaml.vb:43 / MyMsgLogin.xaml.vb:34——Y 位移 300ms delay 60 OutBack(Weak)

**启动页（2 处）**：PageLaunchLeft.xaml.vb:168 PanLaunching 500ms delay 100 OutBack(Weak)；:185 PanInput 300ms delay 50 OutBack(Weak)

**控件（6 处）**：MyIconButton:77（悬停 1.05）、MyExtraButton:63/138/149、MyExtraTextButton:67/106/114、MyCheckBox:72/73/86、MyRadioBox:108/111、MyListItem:443+MyLocalModItem:177

**加载态（2 处）**：MyLoading.xaml.vb:183 镐头反摆 **InBack**(Weak) 350ms delay 250 → :185 正摆 900ms **OutElastic**(Weak)；:219 错误 X 标 scale 400ms delay 300+Wait OutBack

**窗体动画（1 处）**：FormMain.xaml.vb:381-382 窗 Y 600ms delay 100 + 旋转 500ms，均 OutBack(Weak)

**R10 直接对标**：`AniEaseOutBack`（ModAnimation.vb:674-684）注释明示"**有效时间为 1/3**"——过冲发生在动画最后 1/3 时长段。回弹双轨：OutBack（短回弹）+ OutElastic（弹簧多次振荡，仅 toast/镐头两处）。

### 2.5 ⑤ 缓动函数完整清单（ModAnimation.vb:536-742）

**功率枚举**（:539-544）：`AniEasePower` = Weak 2 / Middle 3 / Strong 4 / ExtraStrong 5。

| 类 | 文件:行 | 公式（t 为时间百分比） | 用途 |
|---|---|---|---|
| AniEaseLinear | :585-593 | `t`（Clamp(0,1)，GetDelta 同步裁剪） | 无缓动 |
| AniEaseInFluent | :599-608 | `t^p` | 平滑开始 |
| AniEaseOutFluent | :612-621 | `1-(1-t)^p` | 平滑结束（§1.2 平滑滚动指数 6） |
| AniEaseInoutFluent | :625-634 | In/Out 50/50 组合（AniEaseInout :566-579） | 双端平滑 |
| **AniEaseOutFluentWithInitial** | :638-654 | `(α+1)·p/(1+α·p)`，`α = v0·T/D - 1`（归一化初速度-1；α<0 退化为线性） | **保留初速度**（E2 MyDropShadow 高度动画 4000/5000 px/s） |
| AniEaseInBack | :660-669 | `t^p · cos(1.5π(1-t))`，`p = 3-Power·0.5`（Weak→p=2…ExtraStrong→p=0.5）；"有效时间 1/3" | 回弹开始 |
| **AniEaseOutBack** | :674-684 | `1-(1-t)^p · cos(1.5π·t)` | **R10 回弹过冲主用** |
| AniEaseInCar / AniEaseOutCar | :690-712 | Back+Fluent 组合（中点 0.7 / 0.3） | 平滑-回弹混合 |
| AniEaseInElastic | :718-728 | `t^((p-1)·0.25) · cos((p-3.5)π(1-t)^1.5)`，`p = Power+4`（6-9）；约 60% 到最小值 | 弹簧开始 |
| AniEaseOutElastic | :732-742 | 上式镜像（`1 - ...`）；约 40% 到最大值 | 弹簧结束（toast/镐头） |

**引擎层**（ModAnimation.vb:794-925，E2"自研逐帧"实证）：

- `AniStart()`（:805-851）：独立动画线程（`ThreadPriority.AboveNormal`），1ms 轮询，帧间隔 `< 3ms` 跳过，`RunInUiWait` 派发 UI 线程；`AniSpeed` 全局倍率
- `AniTimer`（:856-925）：命名动画组字典（同名 AniStart → AniStop 覆盖）；`IsAfter` 顺序标记（"之后"动画等前序完成）
- `AniRun`（:931-1064）：**逐帧增量** `property += Lerp(0, Value, Ease.GetDelta(t1, t0))`——每帧从**当前实际值**续算，这是"多次滚轮叠加不重置"的机制根（E2 §1.2）；颜色动画带 `ValueLast` 小数余量修正舍入（:1000-1005）
- 支持类型：X/Y/Opacity/Width/Height/Value/Radius/StrokeThickness/BorderThickness/TranslateX/TranslateY/Double/DoubleParam/GridLength/Color/Scale/TextAppear（乱码打字机）/Code/ScaleTransform/RotateTransform

**R10 移植注意**：PCL2 OutBack ≠ WPF 内置 BackEase（标准三次贝塞尔超调），是**余弦衰减式自研公式**（`cos(1.5πt)` 项产生最后 1/3 过冲）。SWDM 现用 QuinticEase 近似（gui.md §5.4 债#16）——若移植须实现同公式或重新设计，不准以 QuinticEase 充当回弹（曲线性质不同：回弹=过冲后回退，Quintic=单调减速）。

**⚠ 须实测重标定**：全部时长/位移/缩放/指数参数（本节及 §2.1-2.4 所列）。

---

## §3 A3：2.1 可迁移清单

每条 = 机制（PCL2 出处）+ 落点任务（SWDM 2.1）+ 是否超越原计划 + 验证方式。

| # | 机制（PCL2 出处） | 落点任务 | 超越原计划？ | 验证方式 |
|---|---|---|---|---|
| M1 | 110ms swap→30ms 凝实页面切换双通道（FormMain:1503-1539） | R7 过场统一（§6.4 R 差距组）+ 债#4 全链参数标定 | 否（对齐现状 110/30，gui.md §2 差异①已采 110 口径） | AnimationFrameSampler 采样 + 录屏逐帧 + 日间体感复验 |
| M2 | MyPageLeft 列表逐项 -25→+20px OutBack 交错，`Max(15-Id,7)*2` 递减无封顶（MyPageLeft.vb:29-57） | R8/R9 左选项卡出入场（§6.4）；SWDM 现状 stagger 25ms/400ms 封顶 | 部分（PCL2 无封顶+递减节奏=更强连贯感；评估是否解锁封顶） | 逐帧采样交错时序 + 对照读图体感；参数先重标定 |
| M3 | MyPageRight 加载状态机（LoaderWait 400ms 防闪烁门 / Failed 态 / PageOnForceExit 兜底，:173-249） | R1 每步反馈（§6.4）；PageBase 状态机已同构 | 否（已实现对齐项，复用 A2 不变量④） | 逻辑测试（PageState 转移覆盖）+ e2e 读图 |
| M4 | AniEaseOutBack 公式 `1-(1-t)^p·cos(1.5πt)`（ModAnimation.vb:674-684）+ OutElastic | R10 回弹过冲（§6.4）；替债#16 QuinticEase 近似 | **是（超越）**：须自研缓动函数类，禁以 QuinticEase 充当 | 曲线采样比对（0/1/0.5/1 点+过冲峰值与时刻）+ 体感 |
| M5 | AniEaseOutFluentWithInitial 初速度保留（:638-654，α=v0·T/D-1） | 平滑滚动 / 阴影高度 / 位移类 | **是（超越）**：SWDM 现无初速度项缓动 | 采样比对（首帧斜率应=给定 px/s） |
| M6 | 逐帧增量引擎 property += Delta + 独立线程 + RealOffset 标量（ModAnimation.vb:805-1064） | SmoothScrollViewer 多次滚轮叠加不重置（A2 不变量④） | 部分（SWDM 已自研逐帧；增量续算与线程模型须复核一致性） | 滚轮连发叠加测试（中途发第二次滚轮，offset 续算不重置） |
| M7 | MyListItem 行级悬停（背景气球 120ms+按钮组展开+padding 5+25×N，MyListItem.xaml.vb:546-606） | R16/R1 反馈分级（§6.5）；**ModListItem 零宿主死亡组件**接入或裁剪（§4 R2 缺口） | **是（超越）**：与 §6.2 新闻列表复用决策耦合 | button_sweep 扩展覆盖新页行级按钮 + 每钮截图（读图） |
| M8 | 顶部 toast 抽屉（OutElastic 双段 400/200ms + 收高 100ms，ModMain.vb:93-130） | R7"拉抽屉"反馈 + 操作反馈轻量级（§6.5 D4/D5） | **是（超越）**：SWDM 无 toast 组件，须新建（三原则讨论组裁决） | 读图（真实客观判断美观性+改进方向）+ 物理点击消散实测 |
| M9 | 左栏宽度抽屉 180ms OutFluent(ExtraStrong)+阴影联动（FormMain:1568-1592） | R7 抽屉统一（§6.1 全局区侧栏/游戏分区承载） | 部分（宽度伸缩 vs SWDM DrawerSlide 300ms 位移式——取向须裁决） | 读图 + 两种取向原型对照（宽度 vs 位移）后实测 |
| M10 | OutBack 出现处清单 15 处 4 类（§2.4） | R10 一致性审查（§6.4 审计输入） | 否（审计输入，供 grep 式代码评审） | 代码审查 grep + 采样曲线断言 |
| M11 | 标题层文字先左移虚化（X+12 InFluent 150ms+fade，FormMain:1428-1429 / X-18 退场 :1552） | R8 相序（PageTransitionOrchestrator TextFade 相**补位移维度**） | 部分（编排器现 TextFade 无位移；加位移=补残） | 逐帧验证相序（文字位移与淡出同步性） |
| M12 | 滚动条 X+10px 参与页面过场（MyPageRight.vb:422-423/448-451 350/90ms） | R7/R9 过场编排细节（低成本增强） | 是（超越：SWDM 现状无滚动条过场参与） | 读图（注意边缘裁切，wave2c-2 已见底栏裁切先例） |

**裁剪建议（三原则）**：M2 封顶解锁、M9 抽屉取向、M7 行级按钮组形态——均须讨论组先裁后增（用户"非必要不添加"纪律）；M4/M5 为**必做**（R10 判定闭环的前提）。

---

## §4 交叉引用

- SWDM 现状对照：`swdm2/docs/process/takeover_2.1/gui.md`（R 矩阵 v0.7、§5.4 技术债 17 条、§6 开发计划）
- E2 原始交付：gui-lead wave2b 归档 `gui_inv_w2b.md`（本档 §1 为其结论整理，未重验）
- 动画常量单一事实源：`swdm2/src/Swdm2.App/Ui/Themes/Common.xaml:28-49`（SWDM 侧参数重标定的落点）
- PCL2 快照根：`C:\Users\Lenovo\Desktop\程序设计\PCL2_ref\Plain Craft Launcher 2\`（只读禁改）
