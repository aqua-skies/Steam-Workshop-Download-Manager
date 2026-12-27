# M-IA4 实现交付报告（返回栈区域语义 / 分区缓存失效 EnsureSectionGame / 在途请求取消 / NoSecondCurrentGame）

里程碑 4（信息架构重构·gui 域），parent=gui-lead-v3，开发 subagent=dev-ia4（唯一 owner）。全部产品码与测试码未 commit（commit 归 captain）。

## 1. 变更清单与归属表（6 文件，Swdm2.App gui 壳 + UiTests，未 commit）

| 文件 | 动作 | 内容 | 契约 |
|---|---|---|---|
| `src/Swdm2.App/ViewModels/WorkshopBrowsePageViewModel.cs` | 改 | +`_loadCts`/`_loadGameId` 私有字段；`LoadFromSourceAsync` 重写（签名不变）：入口同游戏在途幂等 return（独立 `_loadGameId` 比对）+切游戏 `Cancel` 旧在途 CTS+新建；外部 ct 串联 `CreateLinkedTokenSource`（CanBeCanceled 才建）；await 后双守卫 `token.IsCancellationRequested\|\|_sectionGameId!=appId`；catch OCE 内部取消静默/外部取消"加载已取消"；finally 仅 `ReferenceEquals(_loadCts,cts)` 持有者置 IsLoading=false+Dispose linked；旧 `if(IsLoading) return` 已删（token 机制取代，非保留打补丁） | §2.3 在途请求取消 |
| `src/Swdm2.App/Ui/Pages/GameHubPage.xaml.cs:32` | 改 | `public AppId? GameId { get; init; }`（原 `{get;set;}`），doc 注释加 §2.4 说明；三处构造点全对象初始化器零改（SphereHomePageViewModel.cs:89 / GameSelectPageViewModel.cs:223 / SphereHomePage.xaml.cs:68-70） | §2.4 NoSecondCurrentGame |
| `tests/Swdm2.UiTests/Tests/Browse/InFlightCancellationTests.cs` | 新 | 3 个 [WpfFact]：两条迟到结果泄漏测（A 迟到结果不写入 B 集合/不覆盖已渲染 B）+一条同游戏在途幂等测 | §2.3 红绿 |
| `tests/Swdm2.UiTests/Tests/Guard/NoSecondCurrentGameGuardTests.cs` | 新 | 3 个 [WpfFact]：G1 反射 Current 游戏成员恰=授权持有人（DefaultGameService）；G2 反射 public 可变 AppId 成员禁（init-only 豁免，IsCompilerGenerated 排除编译器生成成员假阳性）；G3 源码 grep Current 游戏声明+public set AppId | §2.4 红绿 |
| `tests/Swdm2.UiTests/Tests/Browse/GameHubSectionGuardTests.cs` | 改 | +1 新测 `Stale_GameId_Entry_Triggers_Reload_And_Renders_New_Game_Only`（共 8 测） | §2.2 端到端红绿 |
| `tests/Swdm2.UiTests/Tests/ZZNavigation/PageNavigationTests.cs` | 改 | +1 新测 `GameId_Overloads_Reject_Null_AppId`（共 11 测）：三 GameId 重载 null 守卫+守卫后状态不变（相对量 depthBefore 断言） | §2.1 红绿 |

§2.1 双栈（Navigate/SwapDirect GameId 重载推 RegionStack、GoBack 游戏栈优先、SwitchGame 清游戏栈保留全局栈）与 §2.2 EnsureSectionGame 守卫本体为 M-IA1/M-IA3 已实现；本里程碑以新测+变异红证收口契约锁定。

### 归属表（T1–T8 → owner / 证据 / 审核签名，队长 15:29 裁决强制）

| 任务 | 内容 | owner | 证据 | gui-lead-v3 审核 |
|---|---|---|---|---|
| T1 | NoSecondCurrentGameGuard 假阳性修复重验（G1 hits 去类型后缀+using 补；G2/G3 真违约隔离） | dev-ia4 执行 / gui-lead-v3 15:37 诊断授权 | out_ia4_24_red2.txt（中间两版本）/ out_ia4_24_t1.txt（终态 pass=1 fail=2）/ build_ia4_t1_uite.txt / build_ia4_t1_drv.txt | 15:46 验收登记（队长 15:45 验收通过 team-message-a4c2ebaa） |
| T2 | §2.3 在途取消实现（LoadFromSourceAsync CTS 重写） | dev-ia4 | out_ia4_23_red.txt（前 pass=1 fail=2）/ out_ia4_23_green.txt（后 3/0）/ build_ia4_t23_drv.txt(0-0) | 15:57 实读逐条审核通过（WorkshopBrowsePageViewModel.cs:243-313） |
| T3 | §2.4 GameId init | dev-ia4 | out_ia4_24_green.txt（3/0，G2/G3 init 后转绿） | 15:57 审核通过 |
| T4 | 四契约绿证据+§2.1 测试断言 bug 修复 | dev-ia4 执行 / gui-lead-v3 15:57 授权 | out_ia4_21_22_green.txt（§2.1 11/0+§2.2 8/0）/ build_ia4_t5_fix_drv.txt(0-0) | 15:57 授权（leader 自写测试断言 bug 归属，T1 先例） |
| T5 | 变异红取证（§2.2 EnsureSectionGame 去丢弃分支 / §2.1 GoBack 单栈化）+逐字还原 | dev-ia4 | out_ia4_22_red.txt(3/5) / out_ia4_21_red.txt(9/2) / out_ia4_22_restore.txt(8/0) / out_ia4_21_restore.txt(10/1) / build_ia4_t5_22_mut|rest.txt / build_ia4_t5_21_mut|rest.txt（均 0-0） | 本报告 §2（变异红=契约测试可反转检测力坐实） |
| T6 | 清 bin+obj 全量重编 0-0×2 | dev-ia4 | build_ia4_t6_app.txt / build_ia4_t6_uite.txt（均 0-0，-warnaserror） | 本报告 §2 |
| T7 | 七族 driver 回归分批跑 | dev-ia4 | out_ia4_reg_{ZZNavigation,DeadButton,HomeSphere,GameSelect,Smoke,Transition,Browse}.txt（合计 102/0）+ build_ia4_t7_drv.txt(0-0) | 本报告 §2 |
| T8 | 本报告 | dev-ia4 | 本文件 | 落盘后报 gui-lead-v3 |

## 2. 双门证据

### 构建门（全量重编 0-0，-warnaserror + `-p:NuGetAudit=false -nowarn:NU1900` 双保险）

- 清 bin+obj 全量重编：`swdm2/build_ia4_t6_app.txt`（App 0-0）+ `swdm2/build_ia4_t6_uite.txt`（UiTests 0-0）= 构建 0-0×2（nullable 增量假绿教训=全量重编才算绿）。
- driver 重建（刷 UiTests.dll 副本）：`build_ia4_t23_drv.txt` / `build_ia4_t5_fix_drv.txt` / `build_ia4_t7_drv.txt`（均 0-0）。

### 四契约红绿明细（8 份 out_*.txt 证据）

| 契约 | 红（前） | 绿（后） |
|---|---|---|
| §2.1 返回栈区域语义 | `out_ia4_21_red.txt`（变异红 pass=9 fail=2：GoBack 单栈化变异=PageNavigationService.cs:153 游戏栈优先改全局栈优先→`GoBack_Pops_Game_Stack_Before_Global_Stack` 精确红，IsType 期望 DummyGameHubPage 实得 DummyLibraryPage；同跑另含 GameId_Overloads 测试断言 bug 红，非产品违约） | `out_ia4_21_22_green.txt` §2.1 ZZNavigation.PageNavigationTests 11/0（含新测 GameId_Overloads 三 null 守卫+守卫后状态不变） |
| §2.2 分区缓存失效 | `out_ia4_22_red.txt`（变异红 pass=3 fail=5：EnsureSectionGame 恒返回 false 变异→5 测 Assert.True 红=失效/换游/幂等/Discard/Stale 端到端全红） | `out_ia4_21_22_green.txt` §2.2 GameHubSectionGuardTests 8/0（含新测 Stale_GameId_Entry_Triggers_Reload_And_Renders_New_Game_Only） |
| §2.3 在途请求取消 | `out_ia4_23_red.txt`（实现前 pass=1 fail=2：两条迟到泄漏测真红；控制测 Same_Game 幂等绿） | `out_ia4_23_green.txt`（实现后 3/0：A 迟到结果不写入 B 集合/不覆盖已渲染 B/同游戏二次在途幂等不重发） |
| §2.4 NoSecondCurrentGame | `out_ia4_24_red.txt`（实现前 pass=0 fail=3：G3 红于真实违约 GameHubPage.xaml.cs:32 `public AppId? GameId { get; set; }`；G1/G2 初含编译器生成成员假阳性，T1 修复后 out_ia4_24_t1.txt pass=1 fail=2=假阳性清零真违约隔离） | `out_ia4_24_green.txt`（init 后 3/0：G1 Current 游戏成员仅授权持有人/G2 无 public 可变 AppId 成员/G3 源码 grep 无未授权声明） |

变异还原证据：`out_ia4_22_restore.txt`（8/0）+ `out_ia4_21_restore.txt`（10/1，唯一红=当时未修的 GameId_Overloads 测试断言 bug，16:12 已修）+ `build_ia4_t5_{22,21}_rest.txt`（均 0-0）。最终树零变异码（两处 MUTATION 注释与变异代码均逐字还原，captain 可随机 grep 复核：`grep -r "MUTATION-T5" swdm2/src` 应无命中）。

### 七族 driver 回归（分批跑，族内全量串跑会挂起）

| 族 | 文件 | 判据口径 | 实测 |
|---|---|---|---|
| ZZNavigation | `out_ia4_reg_ZZNavigation.txt` | 11（基线 10+§2.1 新 1） | pass=11 fail=0 |
| DeadButton | `out_ia4_reg_DeadButton.txt` | 5 | pass=5 fail=0 |
| HomeSphere | `out_ia4_reg_HomeSphere.txt` | 16 | pass=16 fail=0 |
| GameSelect | `out_ia4_reg_GameSelect.txt` | 8 | pass=8 fail=0 |
| Smoke | `out_ia4_reg_Smoke.txt` | 8（含 GameSelectJourneySmokeTests 1） | pass=8 fail=0 |
| Transition | `out_ia4_reg_Transition.txt` | 5 | pass=5 fail=0 |
| Browse | `out_ia4_reg_Browse.txt` | 49（基线 45+§2.3 新 3+§2.2 新 1） | pass=49 fail=0 |

**七族合计 102/0 零回归**，与任务书预计口径（ZZNavigation 11、Browse 49、其余不变）逐族吻合。

## 3. 跨域观察

1. **测试断言-vs-契约三处自写 bug（gui 域内部，非产品违约）**：本里程碑红绿流程当场抓住三处 leader 自写测试断言与既定契约不符：①G1 hits 比较字符串带 `(类型名)` 后缀致与白名单常量永不相等（T1，15:37 授权单行修复）；②§2.1 `GameId_Overloads` 断言 Initialize 后 GlobalStackDepth=1（实为 0=Initialize 不推栈是 M-IA1 契约，`Initialize_Places_First_Page_Without_Stack` 已锁；15:57 授权改相对量 depthBefore 断言）；③同源假阳性（编译器生成成员 `<X>k__BackingField`/`<>c__DisplayClass` 需 IsCompilerGenerated 排除）。队长 16:07 下发质量提醒：新测试跑红前必须做 30 秒断言-vs-契约自审（对照 M-IA1/IA3 既有契约逐条核对期望值），leader 与 dev-ia4 共同遵守。产品码零改动消化这些 bug=契约稳定，测试码收敛。
2. **§2.3 设计交互陷阱（已规避）**：幂等比对不可用 `_sectionGameId`——GameHubSectionGuard Stale 测中 `EnsureSectionGame(B)` 先改 `_sectionGameId` 会使后续 `Load(B)` 误判同游戏幂等而不重发；实现用独立 `_loadGameId` 字段比对，`_sectionGameId` 仅作 §2.2 守卫持有比对源。两字段职责分离=双契约正交。
3. **MainShellViewModel 与下游调用点零触及**：T2 签名不变（`MainShellViewModel.cs:237 await vm.LoadFromSourceAsync(source, app)` ct=default 兼容；`GameHubPage.xaml.cs:110` fire-and-forget 路径兼容）。外部 ct 串联仅在 `CanBeCanceled` 时建 linked token=零默认开销。SN-13 §8 前提链未触及。
4. **无跨域阻塞点需上报**：core AppId（C5-1 守卫）只读消费；其他域文件零改。

## 4. 参数重标定方案

- M-IA4 未引入新动画/时序参数：CTS 取消机制无时序数值（Cancel/token 为即时机语，无退避无重试——同 Resilience 域零重试零退避现状一致，不引入新策略参数）。
- PageNavigationService 现有切换时序（110ms/30ms DispatcherTimer，[参数待重标定]）保持未动；§2.1 变异仅一行（GoBack 栈优先反转）截红后逐字还原，服务行为零净变化。
- Browse VM 加载参数（PageSize 50/SortKey UpdatedAt）保持 D9.2 既有口径。
- R14 悬停读图/R15 全链重标定覆盖面本里程碑无新增（未改 UI 外观）。

## 5. L 遗留处理

| 项 | 状态 | 说明 |
|---|---|---|
| §2.2 广播侧（CurrentGameContext 不可变快照+广播） | 未实现，归 sysfeat S1.3 | 订阅侧 EnsureSectionGame 守卫已实现并锁（M-IA3+本里程碑新测+变异红）；广播侧未实现不阻塞本里程碑契约验收 |
| Browse VM 后台 requery 回灌（A3 遗留→sysfeat S1.x/gui 日间窗） | 日间门 | §2.3 在途取消与 requery 回灌正交（取消发生在 Fetch 在途；回灌属 requery 命令面，未触碰） |
| L-IA2-4（R15 全链重标定） | 日间门 | 本里程碑零新动画参数 |
| L-IA2-5（R14 悬停读图） | 日间门 | 本里程碑零 UI 外观改动 |
| G-R02（R12 六处偏差正式修复） | 归 G-R02 | 本里程碑未触碰 |

## 6. 日间门清单（不夜间硬标定）

1. 切游戏在途取消的用户端复测：球体→GameHub A→工坊分区加载中切 GameHub B（A 加载被取消、B 独占渲染；工坊列表非空时切换=旧条目不残留）。自动化测覆盖逻辑层（InFlightCancellation 3 测），真实输入时序（加载中途切换）须用户端复测。
2. GameId init 只读化的边界复测：游戏区页面构造后 GameId 不可再改（编译期已由 init 锁定；运行期=对象初始化器路径三处构造点人工复核已绿）。
3. Browse 族 UI 外观回归读图（49 测自动化只覆盖逻辑层；R14 口径）。
4. M-IA4 交互链与 M-IA3 主体联测：分区切换 0 步+切换游戏重载链（GameHub→工坊→切游戏→EnsureSectionGame 失效→重载→渲染新游戏）。

## 7. 摘要数字

- 变更 6 文件（2 产品码改 / 4 测试码：2 新建 2 追加），全部未 commit。
- 四契约红绿证据 8 份 out_*.txt：§2.1 变异红 9/2→绿 11/0；§2.2 变异红 3/5→绿 8/0；§2.3 实现前红 1/2→后 3/0；§2.4 实现前红 0/3（含 T1 假阳性清零中间态 1/2）→后 3/0。
- 变异红取证 2 条（EnsureSectionGame 去丢弃分支 / GoBack 单栈化），截红后立即逐字还原，最终树零变异码。
- 构建 0-0×2（清 bin+obj 全量重编 App+UiTests，-warnaserror）；driver 重建 3 次（t23/t5_fix/t7）均 0-0。
- 七族 driver 回归 102/0 零失败（ZZNavigation 11/DeadButton 5/HomeSphere 16/GameSelect 8/Smoke 8/Transition 5/Browse 49），与任务书口径逐族吻合。
- 跨域观察 1 条需组织注意：本里程碑三处自写测试断言-vs-契约 bug（均已当场红绿抓获+授权修复，产品码零改动）；队长 16:07 质量提醒（断言-vs-契约 30 秒自审前置）已传导并遵守。
