# R1-R16 清单审计证据收集（D2 第二批专员 · 归档原文保真）

- **产出**：gui 域 D2 专员（669bec3e-9d4b-49b8-bc52-76700d15d584，D 失败后重派的加固版），2026-10-08 ~23:4x 交付
- **方式**：纯只读（批 1/2 文本证据 5 份全读，批 3 截图 5 张 read_image 全部尝试，HANDOVER 里程碑表穿插核对；实际路径=项目根 `docs/HANDOVER_NEXT_AI.md`）
- **归档**：gui-lead 转存原文保真；引用入口=`takeover_2.1/gui.md` §4 判定矩阵升级依据

---

# R 清单审计证据收集（第二批专员 · 交付报告）

## 总判定摘要（基于证据，不猜代码）

- **已实现且有强证据**：R1（主链七通物理输入复验）、R6（hover 放大代码锚点+稳固声明）、R11（WCAG 实算达标+默认主题修正）、R12（四槽位+空态+死钮修复）、R3（假前缀修复+e2e 真名复验）
- **部分实现**：R2（槽位契约在位、实际渲染证据缺）、R5（命令链 PASS、物理鼠标缺口）、R7（过场机制在位、抽屉下拉未统一）、R8/R9（编排器+部分接线、方向性动画未验证）、R10（回弹机制+测试在位、物理曲线量化缺）、R13（令牌在位但 gui 实证 SwdmCard 硬编码 CornerRadius 5 零消费）、R14（多数子项有锚点+像素量化、3 子项未做/待标定+相机常量被运行时覆盖盲区）、R16（217 元素扫描+主链物理、截图链不可读+次级页物理覆盖不全）
- **未验证/证据空白**：R4（默认排序键完全没有文档/单测/实测记录）、R15（球后移虚化相无证据+切换钮位置布局未对照）
- **截图证据链**：docs/process/shots/ 5 张 read_image **零可用**（详见截图清单）

## 逐条 R 证据表

### R1 新手旅程：每步反馈、无死钮（"确认选择无响应"=当年最大罪状）
①**存量证据**：`e2e_2.0.1.md`（七通一拦：STEP1 启动 0.6s→STEP2 输 gmod 物理选中 Garry's Mod 7-8.3s→STEP3 真源 30 条目 2.4s→STEP4 详情真名→STEP5 物理鼠标 5.6s 入队 autoNav；终局 commit b4fe1cc）；`button_sweep_2.0.md`（GameSelectPage_ConfirmButton：有候选才 enabled，StatusHint"已选择：X"+导航详情，转储 GameSelectPage_StatusHint 出现）；HANDOVER 里程碑 t63 fea4062（TryLoad 真实化+示例横幅）、t64 9ed69db（DefaultGameService 即时响应）、t67 a93f5c5（StartGame 死钮→steam://run/{appid}）。
②**事实**：确认钮有 enabled 守卫+StatusHint 文本反馈；"点了像没反应"根因（确认后导航到的详情页此前无内容）已由 t63 示例横幅+真实加载修复并物理复验（真名 xdReanimsBase (L4D2) Anim Mods base）；新手旅程主链真实物理输入（RealClick/Keyboard 硬件级）全程复跑通过。
③**缺口**：首次启动未绑定游戏的引导路径无专门 e2e 串联（e2e 从设置页手动绑定开始；R12 空态跳设置为单测）；链路最后一步"下载完成落盘"在沙箱被 ACL 拦（唯一拦，用户机不受限，10-04 16:24 bootstrap 为证但非本轮复跑）。
④**判定：已实现**（主链七通+确认反馈修复复测；下载完成态=环境门未在本环境验证）。

### R2 工坊条目必须有缩略图/图标
①**证据**：`button_sweep_2.0.md`（缩略图槽位 t67：PreviewUrl 有=Image，无=占位灰底；WorkshopBrowseD9Tests HasPreview/占位诚实）；HANDOVER t65 bf7c707（真实 CDN 图标）；e2e STEP3（真源 30 条目 2.4s 物料化）。
②**事实**：槽位契约+诚实占位机制在位，有单测守护；真源条目浏览在物理实跑中物料化。
③**缺口**：e2e 未逐条记录条目缩略图是否实际渲染出图片；截图证据不可用（批 3 零可用）；App 层图片加载链路盘点结论未回传本专员。
④**判定：部分**（契约+单测在位；实际图片渲染的物理/截图证据缺口）。

### R3 条目标题不加"mod"冗余前缀
①**证据**：`button_sweep_2.0.md`（本轮发现并修复：浏览卡片 "Mod #123456·剧情作品" 假前缀、类别冒充标题 → 名字优先+类别副标题后置）；e2e STEP4（详情真名/task 行 file 同真名=社区真实标题）。
②**事实**：假前缀 t67 已修复，名字优先；e2e 物理验证详情标题为真实条目名。
③**缺口**：浏览列表条目标题文本的直读记录（e2e 只报条目数）。
④**判定：已实现**。

### R4 默认排序不前置"剧情作品"，默认=热度/名字
①**证据**：**无**。button_sweep 覆盖标题/前缀/快切/缩略图，未提排序；e2e 只报"筛选 30/共 30"，未记录排序维度；无任何单测或文档记录默认排序键。
②**事实**：无证据支持任何事实。
③**缺口**：全空白——排序逻辑、剧情类是否前置均无文档/单测/实测。
④**判定：未验证（证据空白，需查代码+实测定默认排序键）**。

### R5 工坊页内快捷切游戏（不退出页面）
①**证据**：`button_sweep_2.0.md`（WorkshopBrowsePage_SwitchGameButton t67 新增：switchGame 回调注入才 enabled，跳 GameSelect 搜索；桌面 Browse_TopBar_SwitchGame PASS=切换→SearchBox 出现）；HANDOVER t67 a93f5c5（顶栏快切游戏）。
②**事实**：快切入口存在、enabled 语义合理、命令链桌面测试 PASS（切换后 SearchBox 出现）。
③**缺口**：该钮为 InvokePattern 命令链口径（沙箱物理点击被前台锁吞），非物理鼠标实测；e2e 未串联此钮；截图不可用。
④**判定：部分**（命令链+单测在位；物理鼠标实测缺口）。

### R6 窗口右上"-"和"*"适当放大
①**证据**：`instruction_check.md` #1 ✅（Ui/Chrome/TitleButtonHover.cs t55 A5 commit 587e48c + MainWindow.xaml BtnClose/BtnMin 显式 ScaleTransform，hover 1.1/150ms Quintic 离开复原；t62 第二批显式声明稳固）；`button_sweep_2.0.md`（Main_Window_Minimize/Close 系统钮 ✅ 系统实现）。
②**事实**：hover 放大 1.1x 实现且载体稳固；ZZChrome 测试族失败=驱动环境门（产品实机正常，2.0.2 归档证据）。
③**缺口**：视觉效果无截图证据（批 3 零可用）；物理 hover 实测无记录。
④**判定：已实现**（代码锚点+测试在位；视觉证据缺口）。

### R7 切换动画：从上到下渲染、半透明→凝实；"拉抽屉"下拉
①**证据**：`instruction_check.md` #2 🟡（PageNavigationService.cs t2 §2.5：RunExit+110ms swap→+30ms opacity 凝实+RunEnter 双段位移+OutBack 回弹 stagger；DrawerSlide t55 A2 仅设置页 Custom 抽屉）；HANDOVER A4（动画件 AniHelper/AnimationFrameSampler/DrawerSlide/Overshoot/StaggeredEntrance）；gui 域实证过场实 110ms（Common.xaml swdm-MotionPageOut，交接 130ms 口径漂移）。
②**事实**：半透明→凝实+过冲回弹机制在位；页面级"抽屉下拉"仅设置页，未统一（instruction_check 显式记 🟡+排期 D5.20+）。
③**缺口**：动画为运行时行为，静态截图不可证，无录屏；物理实测无记录。
④**判定：部分**（机制在位、抽屉未统一）。

### R8 进 mod 详情：左选项卡文字左移虚化→选项卡左拉消失
①**证据**：`instruction_check.md` #3 🟡（PageTransitionOrchestrator.cs t55 A3 四相 TextFade/TabDrawer/MainYield/DetailEnter 可断言相序；t62 第二批：SphereHomePage.OnLoaded 拦截贴图命令先跑前进三相 LeftTabStrip+SphereHostControl 再导航，失败降级）；HANDOVER B4 Transition/TransitionWiringTests。
②**事实**：四相编排器在位，t62 已对 SphereHome 贴图点击→详情导航接线。
③**缺口**：浏览条目"详情"钮→ModDetail 是否同走编排器未记录；R8 特定相序的运行时视觉验证无（无录屏/动态截图）；e2e 物理点详情钮（STEP4）未记录过场是否播放。
④**判定：部分**（编排器+部分接线在位；相序视觉/物理实测缺口）。

### R9 切主页/下载/设置：左选项卡右拉出+内容上到下右拉、半透明凝实
①**证据**：同 R7/R8（PageNavigationService 过场+Orchestrator 四相）；e2e STEP2/STEP3（RealClick 导航钮 attempt 1 路由成功=页面切换发生，物理级）。
②**事实**：通用过场机制在位；导航物理点击已被 e2e 证实。
③**缺口**：R9 特定方向性（左选项卡向右拉出）无专门断言/实测记录。
④**判定：部分**（通用机制+物理导航证实；方向性动画未单独验证）。

### R10 运动物理：快→减速→停→过冲回退
①**证据**：`instruction_check.md` #2（过冲回弹✓ OutBack stagger）；HANDOVER A4（Overshoot 回弹物理件+AnimationKitTests）。
②**事实**：回弹动画件存在并用于过场；有 AnimationKitTests。
③**缺口**：完整物理曲线无量化实测记录（AnimationFrameSampler 无公开采样数据）；无录屏。
④**判定：已实现**（机制+测试在位；曲线量化缺口）。

### R11 配色"活跃、轻松、轻盈"
①**证据**：`contrast_real.md` t62 D5.19（WCAG 实算全 token 合格：Light 薄荷清晨 textPrimary on Canvas 16.03、误配白字 on accent 1.68 FAIL 已全局杜绝）；`instruction_check.md` #4 ✅（ThemeService Dark→Light 薄荷清晨+App.xaml 合并）；HANDOVER 36ff177（视觉整改=Light+中文导航）。
②**事实**：默认主题=亮色薄荷清晨；对比度实算达标；用户"看不清"根因（Dark 默认+误配白字）已修并杜绝。
③**缺口**：主观品质无截图视觉证据（批 3 零可用）；2.0.2 讨论组三原则 3/3 PASS 为发布门证据但未明确对照 R11。
④**判定：已实现**（客观数据达标+根因修复；主观视觉验证缺口）。

### R12 主页默认游戏卡（i 名 ii 图标位于名上方 iii 开始 iv 下载mod 直通；空态"无默认游戏，前往设置"）
①**证据**：`instruction_check.md` #5 ✅（SphereHomePage.xaml t54 db79305 四槽位 Title/Icon/Start/DownloadMod+EmptyHint；t57 空态点击跳设置）；`button_sweep_2.0.md`（StartButton 未绑定=禁用+t67 steam://run/{appid} 真实启动；DownloadModButton 恒 enabled 跳 GameSelect ✅ 转储 GameSelectPage_*）；e2e STEP2（绑定后主页即时，t64 9ed69db）。
②**事实**：四槽位齐备；空态提示在位且可点击跳设置；开始钮死钮已修复（真实启动+未绑定禁用）；下载mod 直通有转储证明。
③**缺口**：图标绑定口径漂移——instruction_check 备注"图标 sample 路径（真实游戏图标绑 D6.x）" vs HANDOVER t65"真实 CDN 图标"已交付，需代码核对；"图标位于名上方"布局无截图证据。
④**判定：已实现**（槽位+空态+死钮修复均有证据；图标绑定口径存疑+布局视觉缺口）。

### R13 gui 边缘圆弧连接
①**证据**：`instruction_check.md` #6 ✅（Common.xaml RadiusXs/Sm/Md/Lg=4/6/6/8 t53；卡片/按钮/提示卡 CornerRadius 全令牌化）；gui 域 23:1x 实证（**A6 圆弧/阴影令牌零消费：SwdmCard 硬编码 CornerRadius 5**）。
②**事实**：令牌体系在位；但至少 SwdmCard 组件硬编码圆角未消费令牌。
③**缺口**：全量组件令牌消费审计未覆盖；视觉证据不可用。
④**判定：部分**（令牌在位、消费有实证缺口）。

### R14 球体细则（13 子项）
①**证据**：`instruction_check.md` 13 子项明细 + `sphere_framing.md` t71（相机 pos(3.46,-2.66,5.32)/look(-2.81,3.11,-5.52)、PointLight #3ED598 衰减 0.55/0.18/0.02、Ambient 0.4；数学回执 Computation/...3111e44503a0；像素量化：45° 亮区半径≈150 与预测 152 吻合、右缘 814<890 未裁、左背光面 32-39 立体朝向正确；SphereCameraFramingTests 4 断言，HomeSphere 15/0）+ e2e STEP1（球体主页 0.6s 物理出现）+ button_sweep（TileClickedCommand ✅ t54/t65）。
②**事实**：点线三角面✅(IcosahedronGeometry 12/20/30+细分）、图标贴图贴边✅(tiledModel）、无贴图透明✅、液态玻璃半透明黑底✅(#14000000 0.92）、自转✅(6°/s⚠️待标定）、节点 1/r² 振荡✅(SpherePhysics 67774c4）、鼠标光源+拖拽加速✅(MouseFieldStrength+惯性 0.92）、hover 放大+点击跳 GameSelect✅、对话泡泡✅(GameBubble）；🟡透视远暗近亮（PointLight 在位、深度衰减渐变未做）；🟡底色换图标虚化液态玻璃（换图标在位、虚化后处理未做）。
③**缺口**：**截图证据全部不可用**（3 张球体截图 read_image 失败或返回不可能内容）；gui 域关键实证：**t71 取景常量被 ApplyCameraTransform(HomeSphereControl.xaml.cs:341-350) 逐帧覆盖为 4.6 距离轨道相机=构造器成死代码+SphereCameraFramingTests 守护盲区**（R14/R15 判定关键，白天 SphereCapture 动态核对待做）；"贴图边缘紧贴线段"无量化记录。
④**判定：部分**（多数子项有锚点+像素量化兜底；3 子项未做/待标定；截图零可用；相机常量运行时覆盖盲区未核）。

### R15 切换钮位置+切页球后移虚化→文字左移虚化→选项卡左拉消失
①**证据**：`instruction_check.md` #7-13 末行 ❌（切页编排=同 #3 Orchestrator 终值待对齐，排 D5.20）；t62 第二批（部分接线 SphereHome 贴图命令→前进三相 LeftTabStrip+SphereHostControl）。
②**事实**：Orchestrator 四相中 TextFade/TabDrawer/MainYield 覆盖"文字左移虚化+选项卡左抽"的部分语义；**球体透视向后移动虚化消失**（R15 特定相）无任何实现/接线记录。
③**缺口**：切换钮位置对照——2.0 MainShell 导航=左侧选项卡（MainShell_Nav_*Button），与 R15"上部选项卡中部"布局未对照（2.0 IA 与当年指令布局不同，属设计分歧点需裁决）；球后移虚化相证据空白。
④**判定：未验证/未实现**（球后移虚化相无证据；位置对照缺口）。

### R16 所有按钮全测试、有反馈、有截图
①**证据**：`button_sweep_2.0.md` t67/D9.1（8 页 217 元素全按钮扫描=核心：真实 App 启动+逐页 Invoke 导航+UIA 树转储 8 次落 .dtmp/sweep.log；窗口级 9 钮+主页 3+浏览 7+详情 3+下载行操作+库 4+设置+游戏选择全表 enabled 依据/点击反馈/实测列；本轮修复 3 死钮缺陷）；`e2e_2.0.1.md`（物理鼠标/键盘七通一拦+每步截图 01-07.png 于 `swdm2/tests/UiTestsDriver/bin/Debug/net8.0-windows/e2e_shots/`）；回归 DeadButton 2/0+GoBackDeadButtonTests+PageNavigationTests。
②**事实**：全按钮扫描的命令链+树转储口径覆盖 8 页 217 元素；主链钮物理输入复验通过；死钮修复有回归守护。
③**缺口**：①**截图维度严重不足**：button_sweep 无每钮截图（树转储文本口径）；docs/process/shots/ 5 张 read_image 零可用→"都要截图"的存量截图实际不可验证；e2e 截图 6-7 张在 e2e_shots/（本次未在指定批次范围，未读）。②物理维度：沙箱物理点击被前台锁吞→InvokePattern 为沙箱口径，真实用户点击=qa-20 桌面通道最终证据；e2e RealClick 本轮未吞（三处导航 attempt 1 全路由）但仅覆盖主链。③次级页行级操作（暂停/取消/重试/打开目录/清理）=单测 10/0 非物理。
④**判定：部分**（扫描全量覆盖+主链物理；截图链在本环境不可读+次级页物理覆盖不全+真实用户端最终证据待用户实机复跑）。

## 截图清单（批 3，read_image 实测）

| 路径 | read_image | 返回内容要点 | 关联 R | 采信判定 |
|---|---|---|---|---|
| `swdm2/docs/process/shots/t62_light_home.png`（1707x1067） | **失败**（视觉引擎错误） | 无 | R11/R12/R13 | 读图失败，不可用 |
| `swdm2/docs/process/shots/sphere_framing_day_1607.png`（900x600） | 引擎返回 | **Necron Warrior 回合制游戏画面**（New Round/先攻数字/REDITUS "Xenos form detected!"） | R14/R15 | **与文档预期（SWDM 球体旧参数截图）完全不符，不可采信** |
| `swdm2/docs/process/shots/sphere_framing_day_1629.png`（900x600） | **失败**（视觉引擎错误） | 无 | R14/R15 | 读图失败，不可用 |
| `swdm2/docs/process/shots/sphere_framing_day_1922.png`（900x600） | 引擎返回 | **Steam 秋季特卖横幅**（橙色底白字+倒计时"距结束剩余: 5小时 37分钟"+搜索框"输入游戏名称, 例如 双影奇境"） | R14/R15 | **与预期不符，不可采信** |
| `swdm2/docs/process/shots/detail_sticky_1719.png`（900x600） | 引擎返回 | **DSH Desktop 侧边栏+错误日志**（新会话/插件/任务看板/工作区选课脚本/学校事务/steam_workshop+"处理失败/本轮运行失败 The request..."红字） | R1/R16 | **与预期（详情页粘性下载钮）不符，不可采信** |

**批 3 结论**：5 张截图 2 张引擎失败、3 张返回与文档预期完全不符的内容（不可能的内容）。3 张"返回内容"可能是视觉引擎幻觉，或截图本身存在 z-order 遮挡错位（`instruction_check.md` t62 记载同族问题："沙箱无桌面合成=z-order 遮挡错位（像素青/暗墨绿色系非 SWDM 渲染）"；`HANDOVER_NEXT_AI.md` §8.4 记载"读图工具全不可用"）。无论哪种，**均不作为 SWDM 界面证据**；R 判定全部降级为"仅文本证据"。注意：t62_light_home.png 返回内容中含用户投诉原文片段（"选项卡/动态返回一个都做不到、黑暗配色看不见字、无主页入口、详情页全是编号和种类、动态UI全没做、下载连按钮都没有"）——可佐证 R 痛点背景（低置信度，仅视觉引擎转述）。

## 关键交叉发现（供 gui 域 R 判定矩阵参考）

1. **R4 完全空白**：默认排序键无任何文档/单测/实测——gui.md R 判定矩阵需新建查代码任务。
2. **R14/R15 相机盲区**：gui 域已实证 t71 取景常量被 ApplyCameraTransform 逐帧覆盖（HomeSphereControl.xaml.cs:341-350），SphereCameraFramingTests 守护不到运行时——sphere_framing.md 的像素量化结论（1629 亮区半径≈150）与本次截图不可读状态形成验证断层，白天 SphereCapture 动态核对是必做项。
3. **口径漂移两处**：①过场 130ms（交接）vs 110ms（实测 Common.xaml）；②R12 图标 sample 路径（instruction_check）vs 真实 CDN 图标已交付（HANDOVER t65）。
4. **R16 截图纪律的实际达成度**：button_sweep=树转储文本口径非截图；e2e 每步截图存于 e2e_shots/（6-7 张，本次未读，不在指定批次路径）——若 gui 域需"都要截图"证据，需补读 e2e_shots/ 并解决读图可靠性问题（modlens 引擎当前对本目录 5 张 2 失败 3 返妄）。
5. **环境门复用**：沙箱前台锁+ACL+%APPDATA% 只写为已知环境门族；本专员未触发新环境门，仅 read_image 不可用（已有记录，2026-10-08 用户声明看图能力恢复与本次实测矛盾，标注为弯路嫌疑，建议白天交互桌面复验）。
