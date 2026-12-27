# M-IA1 壳/导航骨架 · 实现交付报告

**任务代号**：M-IA1（g_ia_plan.md §3 第一个里程碑；DEV_PLAN_2.1 §3.5 gui 域 G-IA）
**执行者**：gui-ia1-impl subagent（7d138a35）
**leader**：gui-lead-v2
**日期**：2026-10-11 01:20（开工 22:51）
**作用域**：`src/Swdm2.App/Navigation/PageNavigationService.cs` + `tests/Swdm2.UiTests/Tests/ZZNavigation/`（禁越界守住了：Ui/Controls、MainShellViewModel、Core/Steam/Downloads/sysfeat 零接触；未 commit，由 captain 统一处置）

## 1. 变更清单

### 1.1 src/Swdm2.App/Navigation/PageNavigationService.cs（148→244 行，重写）

**契约落点 g_ia_plan §2.1 返回栈区域语义：**

| 变更 | 内容 |
|---|---|
| 双栈拆分 | `Stack<Func<PageBase>> _globalStack`（全局区：下载/库/设置/球体等区域级页）+ `_gameStack`（游戏区：GameHub 起始的分区级页）；原单一 `_backStack` 消亡 |
| 区域路由 | 私有 `enum NavRegion { Global, Game }` + `_region` 字段。**推栈落"出发页"所属区域栈，区域随导航目标同步切换**（导航即区域声明：带 GameId=游戏区，无 GameId=全局区） |
| GoBack() | 契约 C 两级有效返回：游戏栈非空弹游戏栈（游戏内回 GameHub 起始分区），空则弹全局栈（再返回回球体），双栈空返回 false。区域随出栈页归属回退 |
| Navigate 重载 | `Navigate<T>(AppId gameId, Func<T>? factory, bool keepInStack)`——GameId 经调用方 factory 闭包传递给页面（落点=调用方闭包；本服务**不开新页基类、不持有"当前游戏"状态**=§2.4 NoSecondCurrentGame 守住） |
| SwitchGame(AppId) | 游戏区整体作废：清空 `_gameStack`，全局栈保留（跨游戏切换不伤全局返回链）；空守卫 + `CommandManager.InvalidateRequerySuggested()`（死钮纪律） |
| SwapDirect 重载 | `SwapDirect(PageBase page, AppId gameId, bool keepInStack)`——**M-IA2 预留**：球体→GameHub 过场接线落点（g_ia_plan §7 链路 2，StartForward+SwapDirect 范式不变）；现有无 GameId 重载签名零改动 |
| 深度口径 | `BackStackDepth` = 双栈合计（GoBack 命令 CanExecute 依据，t62 死钮修复契约不变）；新增 `GlobalStackDepth`/`GameStackDepth`（测试口径） |
| Initialize | 区域置 Global（App 启动页语义） |

**零回归论证（增量安全核心）**：现有 9 页导航调用点全部走无 GameId 签名 → 区域恒 Global → 推栈只落 `_globalStack`、游戏栈恒空 → 与原单栈行为逐字节等价；`BackStackDepth` 口径不变 → GoBack 命令死钮门（GoBackDeadButtonTests）不受影响（实测 2/2 绿，§2.2）。

**一处既有缺陷修正（服务侧）**：原 `SwapDirect` 推 live 闭包 `() => _current`（pop 时读可变字段）——双栈化后该闭包弹栈返回当前页，连续 SwapDirect 后 GoBack 反复回到当前页、源页身份丢失=契约 C 在服务层即失效。已改为与 Navigate 同快照语义（`var snapshot = _current; Push(() => snapshot)`，同文件头既有不变量）。GoBackDeadButtonTests 从不 exercise SwapDirect（已核读测试源），该修正对其零影响；产品侧唯一调用点 SphereHomePage.xaml.cs:66 的过场行为语义反而被修正为"返回源页"（与 Navigate 一致）。

### 1.2 tests/Swdm2.UiTests/Tests/ZZNavigation/PageNavigationTests.cs（+4 [WpfFact] + 5 stub 页类 + ctor 转换器注册）

新增断言（g_ia_plan §3 三组 + 一条回归红线钉）：

1. `GoBack_Pops_Game_Stack_Before_Global_Stack`（组 1 弹序）：sphere→library→hub(game)→partition(game) 建栈，断言 global=2/game=1；GoBack 序列 hub→library→sphere→false。
2. `SwitchGame_Clears_Game_Stack_Keeps_Global`（组 2 清栈）：内联 (440,730)/(730,4000)/(4000,440) 用例循环；切游戏后 game→0、global 保留=2、GoBack→library。
3. `Global_Stack_Survives_Game_Switches`（组 3 跨切换保留）：三游戏循环（进游戏→深入→切游戏→回全局页→再进下一游戏）；全局栈内容跨切换逐级保留；最终返回链 library→sphere→false 健全。
4. `Navigate_Without_GameId_Pushes_Global_Stack_Only`（§6.1 红线钉）：无 GameId 导航=推栈只落全局栈、游戏栈恒空。

测试侧 ctor 补注册 `swdm-BoolToVisibility`（`Swdm2.App.Ui.Converters.BoolToVisibilityConverter`）——修复**既有**环境缺陷（§3.2 归因），非 M-IA1 行为变更。

## 2. 双门证据

**门① 构建 0-0**（作用域 App+UiTests，`-warnaserror`，锁闭包 Core+Steam+Downloads+App+UiTests）
证据：`swdm2/build_m5_ia1.log` —— `已成功生成。0 个警告 0 个错误`，2.81s（写本报告前最后一次重建）。
命令：`cmd /c "set TMP=%CD%\.dtmp&& set TEMP=%CD%\.dtmp&& dotnet build tests\Swdm2.UiTests\Swdm2.UiTests.csproj -warnaserror > build_m5_ia1.log 2>&1"`

**门② UiTestsDriver 驱动门**（两个前缀各一次运行）
证据：`swdm2/ui_m5_ia1_out.txt`（双门合并）：
- ZZNavigation：`pass=10 fail=0 skip=0 in 3294ms`（6 既有测 + 4 新断言全绿；单测明细文件 `ui_ia1_zz_out.txt`）
- DeadButton（死钮回归门）：`pass=2 fail=0 skip=0 in 2798ms`（`ui_ia1_db_out.txt`）
命令：`cmd /c "set TMP=%CD%\.dtmp&& set TEMP=%CD%\.dtmp&& dotnet run --project tests\UiTestsDriver -- Swdm2.UiTests.Tests.ZZNavigation"`（DeadButton 同构）。
t62 死钮修复三路径（enterTimer 末 / GoBack 后 PushContentDirect / SwapDirect 经 PushContentDirect）原样保留——SwitchGame 新增栈变更点同样加挂 `InvalidateRequerySuggested()`。

## 3. 发现与遗留

### 3.1 既有（非 M-IA1）发现：ZZNavigation 5 测在测试上下文缺转换器资源
首次驱动门 ZZNavigation 原计划"既有测应全绿"不成立：`pass=2 fail=8`，其中 5 个**既有测**因 `ModDetailPage` 的 XamlParseException 失败（`ModDetailPage.xaml:53` `Visibility="{Binding IsSampleMode, Converter={StaticResource swdm-BoolToVisibility}}"`——key 仅在 App.xaml:18 注册，PageNavigationTests ctor 只 merge Common/Accent/Dark → 测试上下文不可解析）。
**归因证据（git stash 对照轮）**：`git stash push -- <两文件>` 还原原代码后重建直跑 → `ui_ia1_zz_stash_out.txt` **pass=1 fail=5**，同样 5 测同签名失败（TargetInvocationException@Initialize / XamlParseException@ModDetailPage.xaml:53:21）⇒ 与 M-IA1 零关系，纯测试上下文环境缺陷。
**处置**：在测试 ctor 补注册转换器（测试文件内、最小侵入、产品码零改动）——ZZNavigation 既有测随之全绿（10/10）。该缺陷的正式修复（把资源注册下沉或改 DynamicResource）不属本里程碑作用域，列为**遗留 L1**。

### 3.2 SP-ia1 坑（测试编写约束，供 M-IA2+ 复用）
UiTestsDriver STA 反射驱动**不泵 Dispatcher 帧** → `NavigateCore` 的 `enterTimer` 不 tick → `_navigating` 永真锁死 → 同一测试内**第二次起所有 Navigate 被吞**（`if (_navigating) return;`）。既有 ZZNavigation 测全部"单 Navigate 设计"正合此约束。M-IA1 新测 `Global_Stack_Survives_Game_Switches` 初版违反该约束（循环内深入用 Navigate）已修正为 `SwapDirect(page, gameId)`（同步无锁存）——已在该测注释内留"⚠SP-ia1 坑"文档。**后续多步栈构建测试一律用 SwapDirect；Navigate 每测至多一次。**

### 3.3 遗留
- **L1**（3.1）：ModDetailPage StaticResource 转换器在测试上下文不可解析——本里程碑以测试 ctor 注册绕过，正式收口（资源下沉/改 DynamicResource）排 gui 域 backlog。
- **L2**：`Navigate` 带 GameId 重载的**动画路径**（swapTimer/enterTimer tick 后区域切换生效的时序）在驱动门内不可达（无帧泵）；M-IA2 球体→GameHub 接线后可在真实消息循环或驱动门帧泵补测下复验。
- **L3**：`SwitchGame(AppId)` 的 gameId 参数目前仅作语义声明+空守卫（服务不持有当前游戏，§2.4）——sysfeat S1.3 广播链到位后，M-IA3/M-IA4 再定是否需要服务侧更强契约。
- **L4**：全量 Ui 驱动门 255(233+22) 未跑（沿用 captain 既定 10-11 白天窗口；ZZNavigation+DeadButton 本域门已绿）。

## 4. 下一里程碑衔接
`SwapDirect(page, AppId)` 重载= M-IA2 球体→GameHub 接线落点已就位；`Navigate<T>(AppId,…)` = M-IA3 分区页 GameId 参数化落点已就位；`SwitchGame` = M-IA4 契约行为级测试落点已就位。本次 MainShellViewModel 零改动=SN-13 前提链未触及（g_ia_plan §5 对账点表时点 M-IA3 不变）。
