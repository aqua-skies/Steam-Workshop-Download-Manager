# M-IA2 实现交付报告（球体→GameHub 接线 / 确认链改向 / GameHub 骨架 / R15 球后移 / 空态引导 / R12 联动）

- 里程碑：g_ia_plan §3 里程碑 2（M-IA2），gui 域
- 执行者：gui-ia2-impl（M-IA1 继任）
- 时间：2026-10-11 凌晨（夜间码模式，验收门拆夜间组随交付即跑 + 日间组排 10-11 上午窗）
- 前置：M-IA1 交付（双栈 PageNavigationService + `SwapDirect(PageBase,AppId,bool)` / `Navigate<T>(AppId,…)` 重载就位）

## 1. 变更清单（只写不 commit）

### 产品码（src，7 处）

| 文件 | 性质 | 要点 |
|---|---|---|
| `src/Swdm2.App/Ui/Pages/GameHubPage.xaml`+`.cs` | 新建 | PageBase 派生骨架页：无参 ctor；`AppId? GameId` / `string? GameName`；Loaded 幂等填充 TitleText/GameIdText/PlaceholderText；AutomationIds=`GameHubPage_TitleText`/`GameHubPage_GameIdText`/`GameHubPage_PlaceholderText`；GameId 缺失=诚实占位（"未选择游戏"/"AppId：未提供"/"请从主页球体或游戏选择页进入。"），不造假数据；全 DynamicResource swdm 令牌；两卡（头部卡+分区占位卡）。**不含分区按钮组/ContentControl**（M-IA3 落点）。 |
| `src/Swdm2.App/Navigation/PageTransitionOrchestrator.cs` | 改（R15） | 新增 `public static readonly Phase[] SphereForwardOrder={MainYield,TextFade,TabDrawer,DetailEnter}`；`StartForward` 增可选 `Phase[]? order=null`（缺省=ForwardOrder，零行为变更）；MainYield 相在球体过场（isRetreat）加 2D 后移近似：`EnsureRetreatTransform`（TransformGroup{Scale,Translate}，RenderTransformOrigin 0.5,0.5）+ scale 1→`RetreatScale`(0.85) 双 DoubleAnimation（QuinticEase）；SphereProfile 改 `textFade(200,100)/tabDrawer(200,0)/mainYield(250,0)/detailEnter(250,0)`。注释标注技术债 #1（相机被 `ApplyCameraTransform` 逐帧覆盖 → 3D 相机退场不可行，只能 2D RenderTransform 近似"透视后移"）。 |
| `src/Swdm2.App/Ui/Pages/SphereHomePage.xaml.cs` | 改（接线） | `ForwardPhaseBudgetMs` 450→**550**（`internal const`，对齐 detailEnter 起点，测试可及）；`OnGameTileClicked`=`TryResolveGameHubTarget` 守卫 → `new GameHubPage{GameId,GameName=tile.Title}` → `StartForward(targets, SphereProfile, SphereForwardOrder)` → `await Task.Delay(550)` → `AppHost.Navigation.SwapDirect(nextPage, gameId)`（带 GameId=区域声明 Game）；AppId≤0/null → 回退 `_vmTileCommand`（旧链降级）；新增 `internal static bool TryResolveGameHubTarget(SphereGameTile, out AppId)`；新增 `ChooseGame_Click`（空态"选择游戏"链接 → GameSelectPage，确认链新终点 GameHub）；catch 兜底保留（编排失败=降级旧链）。 |
| `src/Swdm2.App/Ui/Pages/SphereHomePage.xaml` | 改（空态） | 左卡 Row1 重构：图标框(64×64)+空态 StackPanel（Visibility={Binding EmptyHintVisibility}）：caption"尚未绑定默认游戏，可以："+两横向链接——`DefaultGameCard_ChooseGameLink`（"选择游戏"→ChooseGame_Click）与 `DefaultGameCard_EmptyHint`（id 保留，文本"前往设置添加"→EmptyHint_Click 不变）。 |
| `src/Swdm2.App/ViewModels/GameSelectPageViewModel.cs` | 改（确认链改向） | ctor 增第三参 `Action<GameInfo>? navigateToGameHub=null`；两处 `_navigateToDetail?.Invoke(game)` → `NavigateToGameHub(game)`（注入优先，缺省自导航 `AppHost.Navigation.Navigate<GameHubPage>(game.Id, ()=>new GameHubPage{GameId=game.Id,GameName=game.Name})`）。**`navigateToDetail` 参数保留**=MainShellViewModel 冻结点点名 compat 死参数（文档注 superseded）。 |
| `src/Swdm2.App/ViewModels/SphereHomePageViewModel.cs` | 改（R12） | `DownloadModCommand`：已绑定且 AppId>0 → 自导航 GameHubPage（含 GameId/GameName）；未绑定 → 保留注入 `downloadMod` 旧链（→GameSelectPage）。 |

### 测试（tests/Swdm2.UiTests，4 文件）

| 文件 | 变更 |
|---|---|
| `Tests/Transition/TransitionWiringTests.cs` | +3：`Sphere_Profile_Wires_R15_Three_Step_Timeline`（4 步时间线逐值断言 mainYield 0-250 / textFade 150-350 / tabDrawer 350-550 / detailEnter 550-800，EndMs=800，State≠Idle）；`Sphere_Forward_Budget_Matches_DetailEnter_Start`（`SphereHomePage.ForwardPhaseBudgetMs`==detailEnter.StartMs=SwapDirect 挂树对齐）；`Default_Order_Unchanged_When_Order_Omitted`（缺省 order=ForwardOrder，TextFade 打头，零行为变更回归）。 |
| `Tests/HomeSphere/SphereHomeTests.cs` | +1：`Tile_Resolves_GameHub_Target_Only_For_Positive_AppId`（内联用例 (440,T),(1,T),(0,F),(-5,F),(null,F)；AppId ctor 守卫 C5-1>0 在此归因）。 |
| `Tests/GameSelect/GameSelectPageViewModelTests.cs` | 2 处确认链记录器断言改 `navigateToGameHub: confirmed.Add`（原 navigateToDetail）。 |
| `Tests/Smoke/GameSelectJourneySmokeTests.cs` | Enter 确认后断言目标 `ModDetailPage_TitleText` → `GameHubPage_TitleText`（变量 detail→hub，注释改新链终点）。 |

**未碰（禁越界遵守）**：`MainShellViewModel.cs`（sysfeat 冻结域+SN-13 前提链）、`Ui/Controls`（M5 终态缓动类）、Core/Steam/Downloads/sysfeat 域文件；core `AppId`/`CurrentGameContext` 只读消费。

## 2. 夜间门证据

- 构建 0-0 门（`build_m5_ia2.log`）：**0 警告 0 错误**（03:0x）。⚠️ 偏离说明：首次按任务书原命令（无 NU1900 双保险参数）构建因 nuget.org 本机不可达报 NU1900×5 假败，按全队广播标准（`-p:NuGetAudit=false -nowarn:NU1900`）重跑转绿；NU1900 为 offline 环境假败非代码问题（f73879c8 定性同源）。
- 驱动五族门（UiTestsDriver，输出 `ui_ia2_<族>_out.txt`，前缀=全名起点 `Swdm2.UiTests.Tests.<族>`）：
  - ZZNavigation（契约回归）：**pass=10 fail=0** in 2232ms（`ui_ia2_zz_out.txt`，契约=M-IA1 双栈 10 测全存活）
  - DeadButton（死钮红线）：**pass=2 fail=0** in 2151ms（`ui_ia2_db_out.txt`）
  - HomeSphere/SphereHomeTests：**pass=16 fail=0** in 2517ms（`ui_ia2_home_out.txt`，含新增 `Tile_Resolves_GameHub_Target_Only_For_Positive_AppId`）
  - GameSelect/GameSelectPageViewModelTests：**pass=8 fail=0** in 2297ms（`ui_ia2_gameselect_out.txt`，两确认测已改 navigateToGameHub 记录器断言）
  - Smoke/GameSelectJourneySmokeTests：**pass=8 fail=0** in 59367ms（`ui_ia2_smoke_out.txt`，含改向后 `Journey_2_Game_Select_Bilingual_Hit`→`GameHubPage_TitleText` [PASS]；BrowseItemActionsDesktop 链=ENV-DOWNGRADE 沙箱降级口径，同 M-IA1）

## 3. 跨域观察（发现）

1. **csproj 级构建互斥首例触发（本里程碑为在制方）**：`GameHubPage.xaml:48` 一字符缺陷（`Foreground="{DynamicResource swdm-TextTertiaryBrush"/>` 缺右花括号 `}`）于 02:40 阻断 sysfeat A2 域构建（MC1000），A2 按纪律停手不私改 gui 文件、上报 captain（仲裁=挂起等 gui 闭合，03:0x 已修复+0-0 绿，互斥解除信号=本报告 0-0+GameHubPage.xaml mtime 稳定）。教训：XAML 落盘后应即时跑一次仅 App 域编译（本里程碑按任务书"每编辑即构建"执行，但首次构建发生在 7 文件全写完之后——分节写盘时应插入中间构建）。
2. **Core 在制交叉（03:10-03:12）**：驱动门首次 `dotnet run` 隐式构建拾取他域在制 `AsyncCache.cs`/`IAsyncCache.cs`（CS0535 假败，非 gui 域代码）。处置=冻结编译等他域 0-0 后重跑（mutual-build-mutex 纪律双向适用）。
3. **跨域评估结论**：GameSelect 确认改向 + R12 改向均通过 VM 侧自导航（AppHost 直引范式=MainShellViewModel 顶栏命令同模式）完成，**未动 MainShellViewModel**，**无跨域阻塞点需上报**。过渡落点：`navigateToDetail` ctor 参数保留为 compat 死参数，M-IA3 解冻 MainShellViewModel 后应收口回注入式回调（`navigateToGameHub`），并删除死参数。
4. **贴面聚焦口径**：R11/R14 的悬停放大/对话泡泡=预览态（悬停语义，HomeSphereControl 现有资产），**不加预览页**；点击=本里程碑接线的新链终点 GameHubPage。

## 4. 参数重标定方案（R15 球体→GameHub 过场，禁夜间硬标定）

**当前起点值（经验值，非实测）**：
- `SphereForwardOrder`：MainYield →(重叠100) TextFade → TabDrawer → DetailEnter
- 时长/重叠：mainYield(250,0)、textFade(200,100)、tabDrawer(200,0)、detailEnter(250,0)；`SphereHomePage.ForwardPhaseBudgetMs=550`（SwapDirect 挂树点=detailEnter 起点）
- 后移近似：scale 1→0.85（TransformGroup，2D 透视近似债#1）；translate -40→0（选项卡相）
- 时间线预算：0-250 / 150-350 / 350-550 / 550-800（总 800ms）

**为什么不在夜间标定**：经验复验纪律（参数类经验移植新栈必须实测重标定）+ 任务书硬条款（日间门含读图等级3/几何量化等级5/物理输入等级4，需白天+用户在场）+ R7-R9 裁决口径=PCL2 式过场对照。夜间无桌面合成环境亦无法读图。

**日间怎么测（10-11 上午窗，gui-lead-v2 协调）**：
1. 真实鼠标点击球体贴图（已绑定 AppId>0 的游戏，如 TF2/440）→ 录屏（60fps）球体→GameHub 全过场；读图引擎逐帧复核：① MainYield 缩退起点与 TextFade 左移虚化起点是否"先球后字"可感知（三点序第一点）；② 文字虚化完成 → TabDrawer 左抽衔接是否顺（第二点）；③ DetailEnter（GameHub 进入）到页面可交互总时长（第三点）。
2. 几何量化断言（等级 5）：t=0/250/550/800ms 四帧截图，量球体 MainArea 的包围盒缩放比（应≈1→0.85）与左选项卡位移（-40→0 轨迹）、不透明度（0→1 凝实轨迹）。
3. 物理输入复核（等级 4）：真实鼠标点击贴图 + 回车确认链（GameSelect→Enter→GameHubPage）双入口各 3 次，断言无中间白屏/闪烁、SwapDirect@550 无视觉跳变。
4. 对照基准：PCL2 参考源（`程序设计\PCL2_ref`）同场景过场录帧对照总时长与节奏曲线。

**验收后动作**：参数若调整，`Sphere_Profile_Wires_R15_Three_Step_Timeline` 断言锚同步更新（测试=参数活文档，随重标定改）；`RetreatScale` 若调同走该测。

## 5. 遗留（L）

- **L-IA2-1（M-IA3 必做）**：GameHub 分区按钮组 + ContentControl 主体（mod 工坊/新闻/价格分区）；本里程碑只留占位卡。GameSelectPage/R12 旧入口保持兼容，M-IA3 分区落地后由分区主导导航。
- **L-IA2-2**：`navigateToDetail` compat 死参数收口（M-IA3 解冻 MainShellViewModel 后）。
- **L-IA2-3**：R12 六处偏差正式修复（本里程碑仅入口改向=下载 mod → GameHubPage 方向）。
- **L-IA2-4**：R15 全链参数日间重标定（见 §4），含 HomeReturn 侧（回主页）未接线（回主页过场编排=GameHub→球体的 HomeReturn 序，M-IA3/M-IA4 时点）。
- **L-IA2-5**：R14 贴面悬停预览态与对话泡泡=HomeSphereControl 现有资产，读图复核随日间门同窗做（非本里程碑新增）。

## 6. 日间门清单（不属本代理，报 captain/gui-lead-v2 排 10-11 上午窗）

- [ ] 球体→GameHub 过场截图读图复核（等级 3）
- [ ] 几何量化断言（等级 5）
- [ ] 物理输入复核（等级 4，真实鼠标+回车）
- [ ] 同窗并行项（captain 既定）：255 全量 Ui 回归 + R12/R16 白天专场

## 7. 摘要数字

- 构建：0 警告 / 0 错误（`build_m5_ia2.log`，含 NU1900 双保险偏离说明）
- 驱动门（.UiTestsDriver，03:3x-03:4x）：ZZNavigation **10/0** / DeadButton **2/0** / HomeSphere **16/0** / GameSelect **8/0** / Smoke **8/0**（含新链旅程测 [PASS]）
- 跨域阻塞点：**无**（VM 侧自导航完成全部改向；Core C6.1 在制交叉已由 core 域 7c9a67fd 自修闭合=Core 124/0，本里程碑互斥事件随其闭合解除）
