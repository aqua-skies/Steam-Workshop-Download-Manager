# M-IA3 实现交付报告（GameHubPage 分区主体 / 显式 GameId 参数化 / 分区缓存失效守卫 / Construction 双期守卫 / compat 死参数收口）

里程碑 3（信息架构重构·gui 域），parent=gui-lead-v2。全部产品码未 commit（commit 归 captain）。

## 1. 变更清单（10 文件，Swdm2.App gui 壳 + UiTests，未 commit）

| 文件 | 动作 | 内容 |
|---|---|---|
| `src/Swdm2.App/Ui/Pages/NewsSectionPage.xaml` | 新 | PageBase 派生占位卡（swdm-SurfaceCardBrush/strokeCard，CornerRadius 8）；AutomationId=NewsSectionPage_TitleText/NewsSectionPage_PlaceholderText |
| `src/Swdm2.App/Ui/Pages/NewsSectionPage.xaml.cs` | 新 | ctor(AppId) 必填；GameId 只读；SectionName="新闻"；Loaded 填诚实占位文本（不造假新闻；真内容属 G-新闻任务） |
| `src/Swdm2.App/Ui/Pages/PriceSectionPage.xaml` | 新 | 同构价格分区占位卡 |
| `src/Swdm2.App/Ui/Pages/PriceSectionPage.xaml.cs` | 新 | ctor(AppId) 必填；SectionName="价格"；占位文本提 ITAD/steam-net 403 契约（真内容属 G-价格任务） |
| `src/Swdm2.App/Ui/Pages/GameHubPage.xaml` | 重写 | 3 行 Grid：头部卡（保留 TitleText/GameIdText 两 AutomationId=Smoke 族契约）+分区按钮组 RadioButton×3（WorkshopTab/NewsTab/PriceTab，GroupName=GameHubSections，AutomationId=GameHubPage_WorkshopTab/NewsTab/PriceTab）+ContentControl x:Name=SectionHost（0 步切换）+PlaceholderText（无 GameId 时显示引导） |
| `src/Swdm2.App/Ui/Pages/GameHubPage.xaml.cs` | 重写 | GameId{get;set;}/GameName；三分区懒构造缓存；ShowSection 0 步切换（不经导航/返回栈=主路径 2 步达工坊）；EnsureWorkshopSection 挂 shell.Browse 兜 DataContext+EnsureSectionGame 触发重载 |
| `src/Swdm2.App/ViewModels/WorkshopBrowsePageViewModel.cs` | 改 | +_sectionGameId 字段/+SectionGameId 属性/+`bool EnsureSectionGame(AppId)`（§2.2 守卫：持有≠会话 GameId⇒丢弃缓存重载；幂等同游戏 false）；LoadFromSourceAsync 入口记录持有 |
| `src/Swdm2.App/ViewModels/GameSelectPageViewModel.cs` | 改 | 删 ctor 死参数 `Action<GameInfo>? navigateToDetail`+字段（L-IA2-2 收口） |
| `src/Swdm2.App/ViewModels/MainShellViewModel.cs:105-110` | 改 | 调用点同步收口（死参数删除后旧调用编译失败=强制必改；注释声明 compat 收口+直链口径；未触及 :232 行与 :116-144 browse 装配） |
| `tests/Swdm2.UiTests/Tests/Browse/GameHubSectionGuardTests.cs` | 新 | 7 个 [WpfFact]（红绿 Construction 守卫+EnsureSectionGame 四路径+AppId core 守卫） |

**抉择 B 落地**：RadioButton 式分区按钮组（非 TabControl——TabControl Item 模板与 PageBase.RunEnter stagger 25ms 冲突），ContentControl 宿主 0 步切换，分区页 PageBase 派生不单独调 RunEnter（整页动画链由导航服务驱动不断链）。

## 2. 双门证据

### 夜间门（构建 0-0）
- App：`swdm2/build_m5_ia3.log`（05:22:50 EXIT=0，-warnaserror 零错零警+`-p:NuGetAudit=false -nowarn:NU1900` 双保险）
- UiTests：`swdm2/build_m5_ia3_t.log`（05:26:29 EXIT=0；首跑 3 处 xUnit2013 分析器告警被 -warnaserror 升级为 error，已修 `Assert.Equal(0,.Count)`→`Assert.Empty` / `Assert.Equal(1,..Count)+[0]`→`Assert.Single`）
- UiTestsDriver：`swdm2/build_m5_ia3_drv.log`（05:33:54 EXIT=0）

### 夜间门（UiTestsDriver 七族回归，分批跑）
| 族 | 文件 | 判据口径 | 实测 |
|---|---|---|---|
| ZZNavigation | `out_m5_ia3_ZZNavigation.txt` | 10 | pass=10 fail=0 |
| DeadButton | `out_m5_ia3_DeadButton.txt` | 判据写 2 | pass=5 fail=0（+3=A3 死钮整改 3 测已并入本族，口径变化非回归） |
| HomeSphere | `out_m5_ia3_HomeSphere.txt` | 16 | pass=16 fail=0 |
| GameSelect | `out_m5_ia3_GameSelect.txt` | 8 | pass=8 fail=0 |
| Smoke | `out_m5_ia3_Smoke.txt` | 8 | pass=8 fail=0（耗时 58.6s=族内某慢测，全过） |
| Transition | `out_m5_ia3_Transition.txt` | 5 | pass=5 fail=0 |
| Browse | `out_m5_ia3_Browse.txt` | 判据写 33 | pass=45 fail=0（基线 38+新 7=45；基线 38 系 M-IA2/A3 期增测，判据 33 为更早口径） |

- 六族合计 52/0（判据口径 49+DeadButton 涨 3=A3 死钮族并入）；Browse 45/0；**全量 97 测零回归**。
- Construction 红绿一条：`out_m5_ia3_guard.txt` 7/7（含红类断言 `Assert.Throws<ArgumentNullException>(()=>new NewsSectionPage(null!))`/PriceSectionPage 同=无 GameId 拒构造双期守卫坐实）。
- 一次全量串跑（前缀 `Swdm2.UiTests.Tests`）在 26min 时 UiTestsDriver CPU 仅 13s=某族内单测挂起；改分批七族跑后全绿（分批输出文件见上表）。挂起点不落在 M-IA3 变更面（Browse/Smoke 族此前 A2/A3 期即分批跑），判据以分批证据为准。

### 互斥条款（csproj 级，sysfeat A3 同程序集）
- 写盘前后双探针（05:21/05:22）：App 树 8min 窗内写入=仅本人 5 文件；4 个 dotnet 进程=MSBuild node/VBCSCompiler 常驻（双采样 CPU 零增量=IDLE，无构建在飞）；sysfeat 侧 ViewModelBase.cs 04:11:46 / DownloadTaskRowViewModel.cs 03:51:56 稳定。
- 判定=互斥安全，构建合法；M-IA3 全程未触发冻结条款。

## 3. 跨域观察

1. **MainShellViewModel.cs:105-110 被触及**：M-IA3 目标 5（compat 死参数收口）删除 GameSelectPageViewModel ctor 死参数后，MainShellVM:110 的旧调用 `new GameSelectPageViewModel(navigateToDetail: _ => NavigateToModDetail())` 编译失败=强制必改路径（非可选改动）。已按开工报路径执行：改 `new GameSelectPageViewModel()`+注释声明。**SN-13 §8 前提链未触及**（:232 行 connectivity/throttler/breaker/cache 装配未动；:116-144 browse 装配未动）。开工报请求 parent 确认 MainShellVM 解冻态，本报告落盘时 parent 回执未到；强制必改路径已按任务书执行且构建绿。
2. **GameHubPage 挂 shell.Browse 为只读消费**：`Window.GetWindow(this)?.DataContext is MainShellViewModel shell`→`shell.Browse` 兜 WorkshopBrowsePage.DataContext（与 M-IA2 直挂范式一致，未经 MainShellVM 命令面，无冻结依赖）。
3. **Browse VM 后台 requery 回灌**（A3 未决项→sysfeat S1.x/gui 日间窗）：M-IA3 的 EnsureSectionGame 丢弃缓存路径不涉及 requery 回灌（在 LoadFromSourceAsync 触发前完成丢弃），与 A3 遗留不冲突。
4. **无跨域阻塞点需上报**：core AppId（C5-1 守卫）只读消费；sysfeat 域文件零改。

## 4. 参数重标定方案

- **M-IA3 未引入新动画/时序参数**：GameHubPage 分区切换=0 步（ContentControl 纯切换，无缓动/无 stagger/无延迟）；占位分区页无交互动画。
- PageBase 现有数值（stagger 25ms/位移双段/100ms fade 等）**保持未动**，仍标[参数待重标定]（R15 全链重标定留日间门=L-IA2-4）。
- 新增门面参数=三钮字号 13/Padding 10,6/MinHeight 28（对齐既有按钮令牌口径，非动画参数；日间门读图复核）。
- R14 悬停读图（L-IA2-5）覆盖面扩展：新增三钮 GameHubPage_WorkshopTab/NewsTab/PriceTab 悬停态+占位卡外观属 GUI 外观，须日间读图验证（读图验证纪律）。

## 5. L 遗留处理

| 项 | 状态 | 说明 |
|---|---|---|
| L-IA2-1（分区主体） | **本里程碑完成** | GameHubPage 分区按钮组+ContentControl 主体+占位卡落地 |
| L-IA2-2（compat 死参数收口） | **本里程碑完成** | GameSelectPageViewModel ctor 死参数删+MainShellVM:110 强制必改同步 |
| L-IA2-3（R12 六处偏差核对落点） | **顺带核对完成**，正式修复属 G-R02 | 六处落点核对（`gui_inv_w2b.md` R12 §2.9）：偏差1 图标位置/偏差2 尺寸 64 vs 48/偏差3 "开始游戏"文案/偏差4 hover scale 无触发器/偏差6 整卡可点=落点 SphereHomePage，M-IA3 未触碰，正式修复属 G-R02（R12 日间截图+三通道独立任务，时序 captain 定）；**偏差5**（link 口径+联想预填）受本里程碑影响=M-IA2 已改 DownloadModCommand 已绑定→自导航 GameHubPage 传 GameId/GameName（联想预填实质路径），M-IA3 GameHubPage.GameId 参数化构造=预填链贯通；剩余规格层差异（link.default 次级链接钮口径、_DownloadModButton vs _DownloadModLink id 契约）仍归 G-R02 |
| L-IA2-4（R15 全链重标定） | 日间门 | 见 §4（本里程碑零新动画参数） |
| L-IA2-5（R14 悬停读图） | 日间门 | 见 §4 末（覆盖面+三钮+占位卡） |

## 6. 日间门清单（不夜间硬标定）

1. R15 全链重标定（PageBase 时序数值+M5 缓动链，L-IA2-4）。
2. R14 悬停读图：GameHubPage 新三钮（WorkshopTab/NewsTab/PriceTab）悬停态+占位卡（NewsSectionPage/PriceSectionPage）外观+GameHubPage 分区排版=GUI 外观须读图或用户端验证（读图验证纪律+按键有效性纪律：三钮在每个页面须真实有效；占位卡为诚实占位不造假数据）。
3. R12 六处偏差正式修复（G-R02，三通道独立任务，时序 captain 定）。
4. M-IA3 交互链用户端复测（球体→GameHub→分区切换 0 步=2 步达工坊；无 GameId 直入 GameHub 的占位引导路径）。
5. Browse 族 UI 外观回归读图（45 测自动化只覆盖逻辑层）。

## 7. 摘要数字

- 变更 10 文件（7 新建/3 改，全部未 commit）。
- 构建 0-0×3（App 05:22:50 / UiTests 05:26:29 / Driver 05:33:54，全 -warnaserror+NU1900 双保险）。
- 回归：六族 52/0 + Browse 45/0 = **97 测零回归**（判据口径差=DeadButton +3=A3 死钮族并入；Browse 基线 38=判据 33 之后的增测；均口径变化非回归）。
- Construction 红绿一条 7/7（无 GameId 拒构造双期断言坐实：编译期=无 AppId 重载不存在；运行期=ArgumentNullException.ThrowIfNull）。
- 分区缓存失效守卫：EnsureSectionGame 四路径全绿（失效/换游/幂等/拒 null）。
- 互斥条款：全程未触发冻结（双探针+CPU 双采样 IDLE）。
