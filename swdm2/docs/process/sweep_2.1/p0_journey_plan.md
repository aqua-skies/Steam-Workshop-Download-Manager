# SWDM 2.1 新主旅程 P0 白天专场执行方案（qa 域规划产物）

> 依据 qa.md §5.3.1(L135-137)+g_ia_plan §7。生成 2026-10-11 03:08，作者=qa-lead-v2。
> 触发条件=M-IA2(gui)IA 页面落地结算（gui 广播 0-0+GameHubPage mtime 稳定）即刻插入，不排迭代末。

## 1. 旅程定义（R1 原始指令对齐）

"进→下载mod→输入游戏名→确认选择"每步有反馈、无死钮（R1；"确认选择无响应"=当年最大罪状）。
2.1 新主旅程=**选游戏→工作区→分区**（qa.md §5.3.1；DEV_PLAN 支柱一 IA 重构以游戏为中心）。

分段接入（g_ia_plan §7：M-IA2 起每里程碑输出可复测节点）：
- **段 1（M-IA2 结算即触发）**：球体贴图点击/GameSelect 入口→GameSelect 搜索输入→确认选择→**GameHubPage 落点导航**（壳页可导航+可显示+PlaceholderText GameHubPage_PlaceholderText 在位）
- **段 2（M-IA3 分区接线后）**：GameHubPage 分区按钮组+ContentControl（M-IA3 落点，GameHubPage.xaml:41 注释）→分区切换反馈

## 2. 三要素+稳定轮（执行条件）

- 用户在场桌面会话+真鼠标键盘（R1 对齐）
- 多重稳定轮：连续多轮零 fail 才过；EXIT=-1 间歇（网络/限流）单列不计 fail 但须复测
- 串行执行+单一 dotnet 构建许可+错峰（全局串行锁纪律）

## 3. 结构性失效 4 路径（g_ia_plan §7，逐路径断言）

1. 球体贴图→GameSelect→确认→NavigateToModDetail（详情真加载）
2. 贴图 IncomingPage=GameSelectPage（确认后落点校验）
3. 顶栏 BrowseButton 直达（Browse 链不依赖球体）
4. SwitchGame 命令链（M-IA1 SwitchGame(AppId) 清游戏栈保全局栈；双栈 GoBack 两级返回）

每路径断言=每步反馈可见+无死钮（enabled 对账）+截图归档本目录 p0_<路径>_<步骤>.png+读图（五问模板）。

## 4. 依赖与前置门

- M-IA2 结算（0-0+mtime 稳定≥5min）=段 1 触发
- A3(sysfeat)死钮两族修复=Resume 族/requery 族断言依赖修复后状态真实变迁可断（deadbutton_audit_night1.md）
- WorkshopBrowsePage 重置钮 AutomationId(gui 补)=Browse 链 UI 断言前置
- 环境诚实降级：真源网络不可达=ENV-DOWNGRADE 合法 PASS+逻辑层单测覆盖（同 2.0 口径）；Online 族夜间阻断类比 Steam 3 fail 留白天

## 5. 派工（sub-A/sub-B 不重叠，同 R16 骨架 §6）

- sub-A=段 1 球体→GameSelect→确认→GameHubPage（导航链）
- sub-B=段 2 分区+SwitchGame 命令链+顶栏直达（状态机链）
- 两单 prompt 注入读图五问模板+三要素+自检循环最低地板条款

## 6. 证据落盘

- 截图=docs/process/sweep_2.1/p0_*.png
- 专场报告=docs/process/sweep_2.1/p0_journey_report.md（每路径每步三断言结果+读图结论+失败清单）
