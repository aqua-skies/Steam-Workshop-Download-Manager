# M5 交付报告 · 自研 Fluent 幂函数缓动两件套（gui 域 · wave 2.1）

- 交付：gui-m5-complete（subagent，parent=gui-lead-v2）
- 日期：2026-10-10 22:2x（夜间收口轮）
- 范围：M5=Fluent 幂函数缓动两件套（SwdmFluentEase 已由 leader 复核落盘；本报告收口 WithInitial + 双测试 + 门证据）。M4（OutBack）已交付，零改动。
- 只读对照源：`PCL2_ref\Plain Craft Launcher 2\Modules\Base\ModAnimation.vb`

---

## §1 交付物清单

| # | 文件 | 行数 | 说明 |
|---|------|------|------|
| 1 | `src/Swdm2.App/Ui/Controls/SwdmFluentWithInitialEase.cs` | 145 | **本轮新增**：保留初速度的平滑结束缓动（PCL2 `AniEaseOutFluentWithInitial` 等价） |
| 2 | `tests/Swdm2.UiTests/Tests/Animation/SwdmFluentEaseTests.cs` | 167 | **本轮新增**：SwdmFluentEase 覆盖（9 测） |
| 3 | `tests/Swdm2.UiTests/Tests/Animation/SwdmFluentWithInitialEaseTests.cs` | 243 | **本轮新增**：WithInitial 覆盖（13 测） |
| 4 | 本报告 | — | 任务书指定落盘；被 `SwdmFluentEase.cs` 文档注释引用（"见 SwdmFluentEaseTests 与交付报告 m5_fluent_ease.md §3"） |
| — | `src/Swdm2.App/Ui/Controls/SwdmFluentEase.cs` | 57 | leader 已复核落盘（**勿碰**，仅被测） |

门证据文件（swdm2 根）：`build_m5.log`（全解决方案 -warnaserror 尝试）、`build_m5_scope.log`（本域作用域 0-0 门）、`ui_m5_out.txt`（全量驱动首跑，230 行部分）、`ui_m5_anim_out.txt`（动画作用域门 = **M5 驱动门正式证据**）。

测试增量：UiTests 基线 233（Fact=3+WpfFact=230）→ 预期 **255**（+9+13=22 个纯 [WpfFact]）。

---

## §2 公式与 PCL2 对照

### 2.1 SwdmFluentEase（M5-A，PCL2 平价）

| 项 | PCL2（ModAnimation.vb 只读对照） | SWDM 实现 |
|----|----------------------------------|-----------|
| In | `AniEaseInFluent(t)=t^p`（:599-608） | `EaseInCore(u)=u^P` |
| Out | `AniEaseOutFluent(t)=1-(1-t)^p`（:612-621） | 构造显式 `EasingMode=EaseOut`；WPF 基类分派 `1-EaseInCore(1-t)` |
| 档位 | `AniEasePower` 枚举 Weak=2/Middle=3/Strong=4/ExtraStrong=5；P=6=滚动档（`MyScrollViewer.vb:28`） | `Power` 依赖属性，默认 3（Middle），可写 |

### 2.2 SwdmFluentWithInitialEase（M5-B，PCL2 等价 + SWDM 镜像扩展）

| 项 | PCL2 `AniEaseOutFluentWithInitial`（:638-654） | SWDM 实现 |
|----|-----------------------------------------------|-----------|
| 构造 | `New(InitialPixelPerSecond, TotalSecond, TotalDistance)` | 双 ctor：无参（XAML 友好，默认 v0=500/T=0.3/D=100 → α=0.5）+ 三参（PCL2 调用形态） |
| α | `v0·T/D−1`；α<0 钳 0（:645-648，退化为线性） | `Alpha` 计算属性（同钳制；量纲非法 v0<0/T≤0/D≤0/非有限值 → 0，XAML 安全不抛） |
| Out 公式 | `GetValue(p)=(α+1)p/(1+αp)`（:649-653） | 构造默认 EaseOut；基类分派 `1-EaseInCore(1-t)` |
| In 镜像 | PCL2 **无对应类** | 显式 EaseIn 得 SWDM 镜像项「保留末速度的平滑开始」：`EaseInCore(u)=u/(1+α(1-u))`（首速 1/(1+α)、末速 1+α）=数学镜像非平价 |
| 唯一真实调用 | `MyCard.vb:228-249`（卡片高度展开/收回减速段：InitSpeed=4000/5000 px/s、EaseLength=150-200px、EaseTime=150-400ms；匀速段在前） | 接线候选=平滑滚动续算/卡片高度动画/阴影高度等位移类（接线属后续任务，不在本类范围） |

### 2.3 族模式（与 M4 OutBack 同工程模式）

`EasingFunctionBase` 派生 + 依赖属性 + 构造显式 EaseOut + Freezable `CreateInstanceCore` 克隆钩子。核心理由：WPF 基类 EaseOut 分派恒等式使 Core 只需存 In 镜像，Out 公式自动导出（数值证明见 §4），与内置缓动（Powerease 等）行为完全一致。

---

## §3 样本参考值表（三处一致：`SwdmFluentEase.cs` 注释 / 本表 §3.1 / 测试断言）

### 3.1 SwdmFluentEase：`OutFluent(t)=1-(1-t)^P`

| t | P=2 | P=3 | P=4 | P=5 | P=6 |
|---|-----|-----|-----|-----|-----|
| 0.25 | 0.4375 | 0.578125 | 0.68359375 | 0.7626953125 | 0.822021484375 |
| 0.5 | 0.75 | 0.875 | 0.9375 | 0.96875 | 0.984375 |

（P=6 滚动档 = SmoothScrollViewer 现用 `QuinticEase`(^5) 冒充的债#16 真值档；接线属 G-R10 后续。）

### 3.2 SwdmFluentWithInitialEase：`f(t)=(α+1)t/(1+αt)`

α=1（v0=200,T=1,D=100）：`f(0)=0`、`f(0.25)=0.4`、`f(0.5)=2/3≈0.6667`、`f(0.75)=6/7≈0.8571`、`f(1)=1`；
导数：`f'(0)=2=1+α`（初速度量纲保留）、`f'(1)=0.5=1/(1+α)`。

---

## §4 数值核验回执（双源：手算 + math_computation Python 3.12.10）

- 回执指纹：`runId=vibe-math-v5-C-Users-Lenovo-Desktop-steam-mod-program-ed838977eac1`、`scriptHash=eace5b27`、回执 sha256=`9a8b313d`、exit 0。
- §3.1/§3.2 全表复核与测试断言一致（OutFluent(0.5)/(0.25) × P=2..6；WithInitial α=1 全样本）。
- **分派恒等式证明**：`1-EaseInCore(1-t) ≡ (α+1)t/(1+αt)`，α=0.5/1/2/4 全段误差 ≤ **3.3e-16** → 族模式（Core 存 In 镜像 + EaseOut 分派导 Out 公式）数学成立。运行时实证=`SwdmFluentWithInitialEaseTests.EaseOut_Dispatch_Matches_Pcl2_Formula_On_Grid`（21 点网格 × 3 个 α）+ `SwdmFluentEaseTests.EaseOut_Dispatch_Mirrors_Pcl2_Formula_On_Grid`。
- 形状不变量全真：单调递增、凹（减速集中尾部）、不低于线性（`f(t)-t=αt(1-t)/(1+αt)≥0`）、值域 [0,1]、无过冲（与 OutBack 回弹族性质对照）。
- α 钳制语义：α<0 → 线性（PCL2 原语义；`Below_Average_Initial_Velocity_Degrades_To_Linear` 测）。

---

## §5 构建门结果

- **本域作用域 0-0 门（M5 正式门）**：`dotnet build tests\Swdm2.UiTests\Swdm2.UiTests.csproj -warnaserror`（传递构建 App+UiTests，含全部 3 个新文件）→ `build_m5_scope.log`：**0 个警告 / 0 个错误，3.03s**（修前一次 + 修后复证均 0-0）。
- **全解决方案参考尝试**：`build_m5.log` → 0 警 / **1 错（域外）**：`Swdm2.Steam.Tests\News\NewsClientTests.cs(737,40): error CS0052`（ScriptedStub 可访问性 < StubAccess._stub）= steam-net 域 sn-news-fix3(22d5efee) 在制品。我的两个项目（Swdm2.App、Swdm2.UiTests）在该次构建中**编译通过零警零错**。按"禁碰 Steam 边界"先例（同日 15:09 日志 precedent）未动该文件，转域主处置。
- 构建 discipline：cmd /c 输出重定向（避免 PS 5.1 `>` UTF-16 乱码）；TMP/TEMP=%CD%\.dtmp；禁 --no-build；写盘前查近 2 分钟 swdm2\build_*.txt 写入时间戳确认无在飞构建（21:04 查证清窗）；只写未 commit（commit 由 captain 统一处置）。
- 全局串行构建锁 Captain 21:23 终案已遵照；App 域并行认定（gui 不进 Core/Steam 构建闭包）与本轮一致。

---

## §6 驱动门结果（UiTestsDriver，`dotnet run` 项目模式，STA 反射）

- **M5 驱动门（动画作用域，正式证据）**：`dotnet run --project tests\UiTestsDriver -- Swdm2.UiTests.Tests.Animation` → `ui_m5_anim_out.txt`：
  **`pass=51 fail=0 skip=0 in 3609ms`**
  = 我的 22 测（FluentEase 9 + WithInitial 13）+ M4 OutBack 10 测（零回归）+ AnimationKit 19 测（零回归）。
- **全量驱动首跑**（`ui_m5_out.txt`，21:35-21:41）：执行 230 行后**挂死**在 Downloads 测试之后的网络型旅程区（输出 11 分钟零增长）：
  - 环境证据=今夜网络 degraded：B3-E metadata 探活 `ok=0/4`、`BrowseRealSourceJourney` 走 `steamcommunity.com` 90s 超时链 ENV-DOWNGRADE（拓扑事实：该主机须经 127.0.0.1:7897 代理）。
  - 已杀挂死进程树（仅按 CommandLine LIKE '%UiTestsDriver%' 精确匹配，未误杀他域构建）。
  - 首跑 230 行内我域结果：227 PASS + 3 FAIL（3 Fail 全=my 测试代码 bug，已修并复验全绿，见 §7），无产品类失败。
- **全量 255 门时机**：captain 既定 UiTestsDriver 全量窗口=**10-11 日上午 10-11 点白天时段**（M5 若窗前交付合并一次跑）；本轮交付在窗前，全量合并跑留该窗口。夜间不重跑全量的追加理由：用户正在本机全屏游戏中（fail 截图=游戏桌面，无证据价值；全量驱动 SendInput 热身点击+拉起 App 会打扰用户）。
- 驱动器机制注记：fail 截图=`Capture.MainScreen()` 桌面截图（非测试输出），本任务为纯逻辑层缓动类（无 GUI 外观变更），失败定位走确定性浮点解析（§7），不需要读图（本任务"无 GUI 外观变更"判定与任务书一致）。

---

## §7 测试 SP-2 模式与 3 个自修测试 bug（过程记录）

**SP-2 正解模式**（域纪律）：Xunit.StaFact 2.1.7 只有 WpfFact/WpfTheory（无 WpfInlineData）；裸 [Theory]/[InlineData] 撞 xunit 双义 CS0433。本报告两个测试文件**全部 [WpfFact] + 方法内联用例数组循环**，零参数化特性、零 MemberData。前任隔离区草稿（`swdm2/.dtmp/quarantine_a8ea414c_m5/`）卡 CS0246 的真因即用了不存在的 `[WpfInlineData]`（非 wpftmp 缓存），本轮未重蹈。

首跑 3 FAIL 全部为我测试文件 bug（产品类公式全对——网格比对与样本值首跑即全过），修复后动画门 51/51：

1. `Initial_Velocity_Preserved_In_Physical_Dimensions`：`Assert.Equal(v0, v0Measured, 3)` 容差不足（α=2 档一阶差分误差 6e-4 > precision=3 的 5e-4）→ 改 precision=2。
2. `Constructor_Defaults_And_Dependency_Properties`：我的注释断言 "300·0.3/100−1→α=2" 为**错误算术**（实际=0.9−1=−0.1→钳 0）→ 改设 `DurationSeconds=1.0`（300·1/100−1=2 精确整除）。
3. `EaseIn_Mode_Yields_Swdm_Mirror_Curve`：镜像期望值错误（0.5/(1+2·0.5)=**0.25**，非 1/3）→ 改期望 0.25，镜像 oracle 换独立计算路径 `1−Pcl2WithInitial(1−t)`（避免与 Core 公式同式复读）。

---

## §8 待办（诚实标注，非本轮交付）

- ⚠️[参数待重标定] P 档（PCL2 AniEasePower 2-5/滚动 6）与 WithInitial 默认量纲组合（v0=500/T=0.3/D=100 → α=0.5）= PCL2 VB 栈起点值，SWDM 栈落地后须真机体感复验（经验复验纪律；DEV_PLAN_2.1 §11 全族标记）。
- 接线（属后续任务，不在本交付范围）：SmoothScrollViewer P=6 替换 QuinticEase 冒充（债#16，G-R10）；卡片高度/平滑滚动续算的 WithInitial 接线。
- 全量 Ui 驱动门 255（233+22）= 10-11 日上午白天窗口（captain 既定）。
- 域外债转交：`Swdm2.Steam.Tests\News\NewsClientTests.cs:737` CS0052 → steam-net 域 sn-news-fix3(22d5efee)。

---

## §9 结论

M5 四交付物全部落盘：WithInitial 产品类（145 行，PCL2 等价+SWDM 镜像扩展）、两测试文件（22 测）、本报告。双门证据：本域作用域构建 0-0（`build_m5_scope.log`）、动画驱动 51/51（`ui_m5_anim_out.txt`，含 M4/AnimationKit 零回归）。数值双源核验含分派恒等式证明（误差 ≤3.3e-16）。全量 255 门与全解决方案 0-0 受域外在制品/夜间网络阻塞，均已在正文诚实标注并给出处置路径。未 commit（队长统一处置）。
