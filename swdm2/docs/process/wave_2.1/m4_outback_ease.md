# M4 交付报告 · 自研 OutBack 缓动函数类 + 债修正

- 执行者：M4 实现员（gui-lead 下属，会话 145b52dc）
- 日期：2026-10-09
- 任务来源：DEV_PLAN_2.1 v1.1 M4 =「自研 OutBack 缓动函数类」（禁 QuinticEase 充当，公式 `1-(1-t)^p·cos(1.5πt)`，参数实测重标定）
- 只写不 commit（captain 统一处置）

---

## 1. 改动文件清单（4 个）

| 文件 | 性质 | 说明 |
|---|---|---|
| `src/Swdm2.App/Ui/Controls/SwdmOutBackEase.cs`（新建，~90 行） | 产品代码 | 自研缓动函数类 |
| `src/Swdm2.App/Ui/Controls/Overshoot.cs`（重写） | 产品代码·债#16 修正 | 假过冲 → 曲线真实过冲 |
| `tests/Swdm2.UiTests/Tests/Animation/AnimationKitTests.cs`（A4 区块） | 测试 | 假关键帧断言替换为曲线断言（+2/-1） |
| `tests/Swdm2.UiTests/Tests/Animation/SwdmOutBackEaseTests.cs`（新建，10 测） | 测试 | 缓动函数数学性质 |

## 2. 实现设计

### 2.1 SwdmOutBackEase : EasingFunctionBase（确定性实现，不经 Ease 虚函数性）

- `EaseInCore(u) = u^P · cos(1.5π(1-u))` —— PCL2 `AniEaseInBack` 原式镜像（ModAnimation.vb:660-669）。
- 构造函数设 `EasingMode = EaseOut`（基类默认 EaseIn 不合本类语义）。WPF 基类 EaseOut 分派 `1-EaseInCore(1-t)` **精确导出 lead 指定公式** `1-(1-t)^P·cos(1.5πt)`（= PCL2 AniEaseOutBack，ModAnimation.vb:674-684 只读对照）；显式设 `EasingMode=EaseIn` 得 PCL2 InBack 平价（测试覆盖）。
- `Power` 依赖属性默认 **1.5**（PCL2 AniEasePower.Middle 等价：p=3-Power·0.5；枚举 Weak=2/Middle=3/Strong=4/ExtraStrong=5）；XAML/C# 均可调=重标定通道已暴露。
- `CreateInstanceCore()` = Freezable 克隆钩子（Storyboard 时钟树冻结所需，与 BackEase 同模式）。
- XML 注释含完整标定表 + 重标定提醒（⚠️[参数待重标定]）+ 证据链更正说明。

### 2.2 Overshoot.cs 债#16 修正

- **删除**：`PeakScale=1.03` / `PeakKeyTimeFraction=0.7` / `BuildKeyframes()` / `OvershootKey` 记录（=假过冲模型，公共 API 外部无引用，grep 全域确认仅测试引用）。
- **PopIn**：`0.94→1.03→1` 三关键帧+QuinticEase（假过冲：QuinticEase 无过冲语义，3% 峰值是手摆的关键帧非曲线产生）→ `DoubleAnimation(FromScale 0.94 → FinalScale 1, 300ms) + CreateEase()`，过冲回弹由曲线自身产生；保留 A7 终态钉死（Completed 回调钉 scale=1）。
- **PopOut**：1→0.94+淡出 200ms 的 QuinticEase → `CreateEase()`（PCL2 退出平价：MyExtraTextButton 退出同样使用 AniEaseOutBack）。
- **新增**：`CreateEase()`（PopIn/PopOut 与模型采样同一来源，每次 new 避免 Storyboard 冻结冲突）；`SampleEntryScale(t)`（纯逻辑模型采样=FromScale + Δ·Ease(t)，沙箱无渲染可断言）。
- **ElasticPopIn**：不动（ElasticEase 具真实弹性语义，spec 备选通道）。

## 3. 证据链数值复核（推翻任务书转述值，弯路嫌疑已复验）

数值实算（本任务 2026-10-09，公式 `1-(1-t)^P·cos(1.5πt)`）：

| P | 峰值幅度 | 峰值时刻 | f(1/3) | f(0.5) | f(0.7) |
|---|---|---|---|---|---|
| 0.5 | 1.602366 | 0.6103 | 1.0 | 1.5 | 1.540979 |
| 1.5（默认） | **1.258050** | **0.5385** | 1.0 | 1.25 | 1.162294 |
| 2（PCL2 Weak） | 1.177663 | 0.5143 | 1.0 | 1.176777 | **1.088892** |
| 3.0 | 1.089631 | 0.4789 | 1.0 | 1.088388 | 1.026668 |
| 3.5 | 1.065122 | 0.4657 | 1.0 | 1.0625 | 1.014606 |

**推翻点**：任务书引「峰值≈+8% 出现在≈70% 时长处」实为 **P=2 曲线在 t=0.7 的单点采样值 f(0.7)=1.0889**，被误读为峰值；真峰值见上表（PCL2 源码 ModAnimation.vb:674-684 与数值复算双证）。

**包络判据**：「峰值时刻∈[0.65,0.75]×时长 + 峰值幅度∈[1.05,1.09]」对本公式族**数学不可同时满足**：峰值时刻随 P 单调降，仅当 P→0 时趋于 2/3 但幅度同时趋于 2.0；幅度 1.05-1.09 需 P∈[3.0,3.5]，峰值时刻随之降至 0.466-0.479（公式族固有界）。故测试断言=**公式真值 + PCL2 源码平价采样点**；幅度包络经 P∈[3.0,3.5] 可达=作为重标定通道验证写入测试（`Recalibrated_Power_Hits_Target_Amplitude_Envelope`），最终 P/时长/幅度留真机体感复验。

**不变量**（PCL2「有效时间 1/3」源注释实证）：f(1/3)=1 精确（cos(π/2)=0 项归零）——曲线在 1/3 时长处恰好到达终值，过冲只发生在其后。

## 4. 测试断言清单（SwdmOutBackEaseTests 10 测 + AnimationKitTests A4 区块）

- 端点：Ease(0)=0 / Ease(1)=1（容差 1e-9）。
- PCL2 平价采样点（P=1.5, t∈{0.1, 0.2, 1/3, 0.5, 0.7, 0.9}，独立复算 oracle，1e-12）。
- f(1/3)=1 恰好（有效时间 1/3 不变量）。
- 峰值时刻/幅度（P=1.5 → 1.25805@0.5385；P=2 → 1.177663@0.5143）。
- 包络不越界：t∈(0,1) 内 0≤f(t)≤峰值（无负向预期穿透、无超峰值越界帧）。
- 回弹段严格在 1/3 之后 + 峰后单调回退至 1（回弹=过冲后回退，非振荡）。
- 重标定通道：P∈{3.0, 3.2, 3.5} 峰值∈[1.05,1.09] 且时刻<0.5（公式族固有界）。
- EaseIn 模式 = PCL2 AniEaseInBack 镜像平价（含负预期）。
- Power DP 默认 1.5 / 可写 / 影响输出；EasingMode 默认 EaseOut。
- 在位使用（A4）：`Overshoot.SampleEntryScale` 端点=0.94/1、峰值=0.94+0.06×1.25805≈1.0155@≈0.539、`Overshoot.CreateEase()` 为 SwdmOutBackEase 且 Power=1.5、PopOut 不抛。

## 5. QuinticEase 剩余使用位置（非过冲用途，已逐点核实**不动**）

| 文件:行 | 用途 | 为何不属冒充过冲 |
|---|---|---|
| `Ui/Chrome/TitleButtonHover.cs` ×4 | 标题钮 hover scale 1→1.1 逼近 | 单调逼近，无过冲语义（非 1.1 之上回弹） |
| `Ui/Controls/DrawerSlide.cs` ×4 | 抽屉下滑/上滑位移 | 位移动画，M9 抽屉取向待裁决 |
| `Ui/Controls/SmoothScrollAttach.cs:73` / `SmoothScrollViewer.cs` | 平滑滚动 | Fluent 族（指数 6）近似债，属 M5/平滑滚动任务，非过冲 |
| `Ui/Controls/StaggeredEntrance.cs:72,77` | 行入场淡入+位移 | PCL2 同场景用 OutFluent/OutBack 混合，属 M2 范围 |
| `Navigation/PageTransitionOrchestrator.cs:135,138` | 页面过渡淡出+位移 | 平移/淡入，PCL2 同场景用 InFluent/OutBack，属 M1/M11 |
| `Ui/Controls/SwdmCard.xaml.cs:126` | 箭头旋转 180° | 纯旋转 |

SmoothScroll/StaggeredEntrance/PageTransition 三处的 PCL2 平价改造（OutFluent/OutBack 接线）超出 M4 范围（M5 已在途完成 Fluent 族；其余为 M1/M2/M9 后续任务）。

## 6. 构建与回归（双双通过）

- **构建门（最终）**：`dotnet build Swdm2.sln -warnaserror` = **0 警 0 错**（13:45，全树含各域 2.1 在途成果后复跑，日志 `swdm2/build_m4_final.log`；首次通过 11:05=`swdm2/build_m4.log`）。构建全程串行，零并发。
- **Ui 全量回归（最终）**：**17 前缀 184 pass / 0 fail / 0 skip**（UiTestsDriver 沙箱通道，SP-3 双通道限制下 qa.md §5.4/§6.2 sanctioned 路径，反射执行同一批测试，断言同源）：
  - 15 原前缀合计 171/0/0：Animation **29**（=基线 18−1 删+2 A4 替换+10 新测，M4 全过）、Browse 32（+3 他域）、Controls 10、DeadButton 2、Downloads 10、GameSelect 8、HomeSphere 15、Library 10、ModDetail 19、Settings 15（+5 他域）、Themes 13、Transition 2、Updates 6、Connectivity 0、Logging 0（见下）。
  - 新增 2 前缀（sysfeat 波次新命名空间）：Community 7/0、Configuration 6/0。
- **口径说明（诚实标注）**：基线 Connectivity(5)/Logging(4) 两前缀的测试文件为**未跟踪文件**（git 无记录），在 13:2x sysfeat 波次命名空间重组中被删除/合并（目录已不存在）；替代覆盖=新 Community(7)+Configuration(6)+Browse/Settings 增量，全绿。旧 9 测试与新增测试的 1:1 去向属 sysfeat 域重组记录，M4 侧只确认：**当前在树上的全部逻辑层测试 184 个零失败**。
- **根因记录（弯路已破，可复用教训已入技能库 proc_pre_dec59e7240d）**：中途回归卡阻的 wpftmp `CS0246 StateConnectivityGate`=**陈旧 bin/obj 缓存**（多域并发构建风暴污染，非缺类——13:2x captain 侧全清 bin+obj 重建印证；`dotnet clean src/Swdm2.App` 即修复）；CS0433/CS0246 系列=M5 执行者测试瞬态（其自修+文件由 gui-lead reconciliation 删除收口）。
- 回归重跑命令：
  ```
  cmd /c "set TMP=%CD%\.dtmp & set TEMP=%CD%\.dtmp & dotnet run --project tests/UiTestsDriver -- Swdm2.UiTests.Tests.<前缀>"
  ```

## 7. 重标定 TODO（留真机体感复验）

1. 真机桌面跑 Swdm2.App，对照 PCL2 体感观察 Overshoot 件过冲幅度（P=1.5 时在位峰值 scale≈1.0155，因 Δ=0.06 较小）。
2. 若需更大可见过冲：调 `SwdmOutBackEase.Power`（幅度 1.05-1.09 档=P∈[3.0,3.5]）或重标 Overshoot.FromScale/DurationMs（spec 起点值 0.94/300ms）。
3. PCL2 各场景（MyIconButton 1.05/MyExtraTextButton +0.15 等）平价 P 档对照（Weak=2/Middle=1.5）。
4. 参数最终值落 `Ui/Themes/Common.xaml`（swdm-Motion* 单一事实源，D-08）。
