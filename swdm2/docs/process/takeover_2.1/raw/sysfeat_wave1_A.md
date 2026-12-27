# SWDM 2.1 接手报告 · sysfeat 域 subagent-A（ViewModel 层）

回收时间：2026-10-08 22:47 · 只读盘点：11 个子域 VM 文件 + 13 个子域测试文件；零产品代码改动、零测试改动、零 commit。行数以 read 工具 total 为准，测试数为 xunit attribute 计数（概数）。所有证据 `文件#行号`。

---

## 一、文件清单与职责

### 1.1 `ViewModels/` 子域文件（11 个）

| 文件 | 行数 | 类名 | 职责 |
|---|---|---|---|
| MainShellViewModel.cs | 261 | MainShellViewModel : ViewModelBase, IDisposable | 主壳 VM：持有全部 7 个页面 VM、8 条导航命令、Browse 真源装配、详情页下载回调接线 |
| WorkshopBrowsePageViewModel.cs | 436 | WorkshopBrowsePageViewModel : ViewModelBase | 工坊浏览：筛选链/排序/分页/重建；真源 LoadFromSourceAsync；条目级动作（详情/下载）；顶栏当前游戏 |
| WorkshopBrowseItem.cs | 106 | WorkshopBrowseItem(record) + BrowseSortKey(enum) | 浏览条目不可变 record：FromEntries 真源工厂 + SampleData 合成千项（测试共用） |
| ModDetailPageViewModel.cs | 443 | ModDetailPageViewModel : ViewModelBase + DependsRow/ConflictRow(record) | mod 详情：API→社区回退→评论加载链；字段来源标注；冲突检测；下载入队 |
| DownloadsPageViewModel.cs | 229 | DownloadsPageViewModel : ViewModelBase, IDisposable + DownloadCategoryNode | 下载页：行注册、类别树（游戏→目录）、过滤、Q 列、三档通知、完成弹窗、工具栏四命令 |
| DownloadTaskRowViewModel.cs | 202 | DownloadTaskRowViewModel : ViewModelBase | 下载任务行：七态映射、进度六字段（速度/ETA/分段/大小/状态/Q）、行级四命令 |
| GameSelectPageViewModel.cs | 221 | GameSelectPageViewModel : ViewModelBase | 游戏选择：防抖 350ms+在途取消、本地别名即时+在线合并、回车挂起幂等 |
| SphereHomePageViewModel.cs | 139 | SphereHomePageViewModel : ViewModelBase | 球体主页：瓦片/默认游戏卡四槽位、开始游戏/下载 mod 直通 |
| GameAliasTable.cs | 107 | GameAliasTable(静态) | 游戏名归一化（NFKC+小写+字母数字）+ 27 款游戏别名表 + 精确→子串两级匹配 |
| RelayCommand.cs | 33 | RelayCommand : ICommand | 最小 ICommand：Execute+CanExecute+RequerySuggested 转发 |
| ViewModelBase.cs | 26 | ViewModelBase(abstract) | INotifyPropertyChanged + SetProperty + RaisePropertyChanged |

注：`ViewModels/` 另有 ConnectivityBarViewModel.cs(157)/LibraryPageViewModel.cs(280)/SettingsPageViewModel.cs(367)——不在本子域（sysfeat-B 的服务层域），未盘点。

### 1.2 关键命令与依赖（逐文件）

**MainShellViewModel**（构造参数：IPathService paths、IDownloadQueue queue、IDownloadProvider provider、DownloadScheduler scheduler、IDownloadEventBus bus、IConnectivityController? connectivity、ISteamWebApiClient? api、ICommunitySource? community、ICommentSource? comments、IWorkshopUpdateSource? updateSource —— 全部来自 Core/Downloads/Steam/App 服务域）
- 命令：NavigateModDetail/Downloads/Browse/GameSelect/Library/SphereHome/Settings（#154-210，恒 canExecute）；GoBackCommand（#151-153，canExecute=`AppHost.Navigation.BackStackDepth > 0`）
- 关键方法：NavigateToModDetail(PublishedFileId)（#250-255，Browse→Detail 传真实 id）；LoadBrowseRealAsync（#218-233，fire-and-forget 真源加载，失败注释称"VM 内部已展示双保险"）
- 真源装配：`new CommunityWorkshopBrowseSource(AppHost.HttpFactory)`（#226）；默认 L4D2=AppId 550（#225）；Browse VM 空起步 `Array.Empty<WorkshopBrowseItem>()`（#119）+ `isSampleData:false`（#142）
- StartGame（t67）：`steam://run/{appid}` Process.Start + catch 静默（#181-194）

**WorkshopBrowsePageViewModel**（构造参数：source、openDetail、downloadTaskFactory、queue、downloads、provider、scheduler、navigateToDownloads、defaultGame、switchGame、isSampleData）
- 命令：NextPage（#300，canExecute=CurrentPage<TotalPages）、PrevPage（#301，canExecute=CurrentPage>1）、ResetFilters（#302-310，恒 true）、OpenItemDetailCommand（#320-322，canExecute=_openDetail!=null）、DownloadItemCommand（#323-325，canExecute=工厂+队列非 null）、SwitchGameCommand（#331-333，canExecute=switchGame!=null）
- 真源：LoadFromSourceAsync（#189-233）——IsLoading 防重入（#192）、PageSize=50 请求（#197-201）、FromEntries 转换（#205）、Empty 显式提示（#213-214）、SteamError→中文 MapErrorMessage（#236-247）
- 筛选链 Rebuild（#389-423）：搜索+标签+作者→排序→分页→重建 PageItems

**ModDetailPageViewModel**（构造参数：paths、queue、downloads、provider、scheduler、navigateToDownloads?、api?、community?、comments?）
- 命令：DownloadCommand（#195，恒 canExecute=true）、ReloadCommand（#196-197，canExecute=!IsLoading）
- 加载链：LoadDetailAsync（#202-308）API→失败整体社区回退（#229-243）→字段级回退增强（#260-288）→冲突检测（#319-357）→评论（#372-405）；TryLoadAsync（#364-369）Browse 入口
- 示例兜底：Title="示例 mod · Workshop Download Demo"（#192）、Dependencies 示例 A/B（#193）；IsSampleMode 属性（#89）

**DownloadsPageViewModel**（构造参数：IDownloadEventBus bus）
- 命令：Pause/Resume/Retry/CancelSelectedCommand（#74-81，canExecute=_selectedRow?.CanXxx ?? false——选中行状态机联动）
- 核心方法：RegisterRow（#85-91）、OnSnapshotAsync（#138-167，总线订阅+Dispatcher marshal+完成弹窗）、ApplySnapshot（#170-188，Q 列+三档通知）、MapNotificationKind（#191-199）

**DownloadTaskRowViewModel**（构造参数：DownloadTask task、IDownloadProvider provider、DownloadScheduler scheduler）
- 命令：PauseCommand（#107）、ResumeCommand（#111，**文字降级**：OnResume#116-117 只改 StateText）、RetryCommand（#112，scheduler.RetryAsync）、CancelCommand（#113，provider.CancelAsync）
- 状态机：CanPause=Preparing/Downloading（#84）、CanResume=Paused（#85）、CanRetry=Failed（#86）、CanCancel=非终态（#87-88）
- Apply（#120-143）：七态映射 MapState（#147-158）+六字段+InvalidateRequerySuggested（#142）

**GameSelectPageViewModel**（构造参数：IStoreSearchClient? storeSearch、Action<GameInfo>? navigateToDetail）
- 命令：ConfirmCommand（#87-88，canExecute=Suggestions.Count>0）
- 防抖：DispatcherTimer 350ms（#81-85）+CTS 在途取消（#95-97）；回车挂起 _enterPending（#202-208）；幂等 _pendingEnterGame（#183-185）
- ConfirmSelection 两个重载（#178-199）+ HandleEnterKey（#202-208）

**SphereHomePageViewModel**（构造参数：navigateToGameSelect?、startGame?、downloadMod?、DefaultGameService?）
- 命令：TileClickedCommand（#66-67）、StartGameCommand（#70-72，**canExecute=_defaultGame?.Current is not null——未绑定=禁用非死钮**）、DownloadModCommand（#73）
- ApplyDefaultGame（#104-138）：CDN header 图 + 瓦片刷新 + 订阅 InvalidateRequerySuggested（#82）

**GameAliasTable**（静态，无依赖）：KnownGames 27 款（#22-50）、Normalize（#57-64）、Match（#71-106 精确→子串）

**RelayCommand**：双构造（Action / Action<object?>）；CanExecuteChanged 转发 CommandManager.RequerySuggested（#28-32）

**ViewModelBase**：SetProperty（#15-22）、RaisePropertyChanged（#24-25）

### 1.3 View 绑定关系（GUI 域只读确认）

- MainWindow.xaml.cs：`DataContext = AppHost.Shell`（MainShellViewModel）
- Views/ModDetailPage.xaml ← ModDetailPageViewModel（MainShellVM 工厂 #155-156/#250-254）
- Views/DownloadsPage（NavigateDownloadsCommand #157-159）+ Ui/Pages/Download/DownloadPage.xaml.cs 亦 type-check DownloadsPageViewModel
- Ui/Pages/WorkshopBrowsePage.xaml ← WorkshopBrowsePageViewModel（工厂 #162-164；无 DataContext 时空起步 #32-33）
- Views/GameSelectPage.xaml ← GameSelectPageViewModel（#166-168）
- Ui/Pages/SphereHomePage.xaml ← SphereHomePageViewModel（#198-200）
- Views/LibraryPage / Ui/Pages/Settings/SettingsPage ← 各自 VM（非本子域）

---

## 二、交接声明逐条核对表

| # | 声明 | 代码证据 | 结论 |
|---|---|---|---|
| 1 | MainShell 导航接线+真源接线 | 导航 8 命令（#151-210）；真源 CommunityWorkshopBrowseSource（#226）+空起步（#119/#142）+LoadBrowseRealAsync（#144/#218-233） | **一致** |
| 1b | "SampleData 两处已删" | 生产接线两处删除属实：MainShellVM #119（Array.Empty 替代 SampleData）+ WorkshopBrowsePage.xaml.cs#30-33（无 DataContext=空 VM）。**残留**：WorkshopBrowseItem.SampleData 方法本身仍在（#63-95，测试/虚拟化基准共用，注释自述）；ModDetailPageVM ctor 示例 Title/Dependencies（#192-193，IsSampleMode=#89 诚实标注） | **一致（两处删除属实）+补充：域内仍有受控示例残留，均有显式标注、非生产路径** |
| 2 | ModDetail TryLoadAsync(PublishedFileId) 真实化（t63） | #364-369 关联真实 id 立即加载；MainShellVM#250-255 Browse 入口传真实 id | **一致** |
| 2b | EnrichDetailAsync 社区回退（API 401 死路→整体回退）（t70） | #229-243 API 失败→`_community.EnrichDetailAsync(pubId)` 整页回退；#237-240 字段来源标注"社区回退/字段缺失"；注释 #221-223 明示 401 实测 | **一致** |
| 2c | 双失败合计 ErrorMessage（t70） | #226 无社区源=单原因；#232 双源失败=`API {apiResult.Error}；社区回退 {communityResult.Error}` | **一致** |
| 3 | Browse CommunityWorkshopBrowseSource 真源（t68，30 真实 L4D2 条目） | MainShellVM#226/#144；VM LoadFromSourceAsync #189-233；PageSize=50 请求（#201）。30 条口径=Steam 域 CommunityWorkshopBrowseSource 注释"本机实测 200+30 真实条目 id/标题/预览图"（缓存 200+实拉 30，社区 HTML 每页 30；VM 要 50 实得 30） | **一致（30 口径来自 Steam 域源码注释，非 VM 域可独立核验）** |
| 3b | 名字优先排序 | SampleData 名字池优先无编号前缀（WorkshopBrowseItem#68-73）；类别降为副标题（#28-29）；默认排序=UpdatedAt desc（VM#54-61）。注意"名字优先"指**展示命名**不是排序键 | **一致（措辞注意：是"名字优先展示"，排序默认仍按更新时间）** |
| 3c | 顶栏快切游戏 | CurrentGameText（#254-258）+SwitchGameCommand（#331-333）+DefaultGameService 订阅（#334-347）。**断点：switchGame 导航 GameSelect，但 GameSelect 确认不 Bind 默认游戏（见跨域议题 3）** | **部分一致（按钮接线真实有效，但切换后当前游戏不会变）** |
| 3d | StartGame 死钮修复→steam://run/{appid}（t67） | MainShellVM#181-194；SphereHomeVM#70-72 canExecute=已绑定才可用 | **一致** |
| 4 | Downloads+Row 与下载队列交互（入队契约） | 契约=`IDownloadQueue.EnqueueAsync(DownloadTask)`（接口在 **Swdm2.Downloads 域** Queue/IDownloadQueue.cs#12）。VM 调用点：ModDetailPageVM#423、BrowsePageVM#367；参数=DownloadTask（DownloadTaskId.New()+WorkshopItem+app+paths.WorkshopContent(app)，构造样板 MainShellVM#122-133 / ModDetail#417-421）。行注册：`new DownloadTaskRowViewModel(task, provider, scheduler)` → `_downloads.RegisterRow(row)`（ModDetail#426-427、Browse#372-373，Dispatcher.Invoke）+navigateToDownloads 回调 | **一致** |
| 4b | IDM 式行行为 | 状态机映射七态（Row#147-158）；进度聚合六字段 Apply（#120-143）；Q 列排队序（Downloads#174-182）；三档通知（#191-199）；完成弹窗去重（#151-164，NotifiedComplete）。**限速/节流在总线侧非 VM（Downloads#16 注释自述）；断点续传=Pause/Resume 状态机存在，但 Resume 命令只是文字降级（Row#116-117），而下游 DownloadScheduler.ResumeAsync 已存在（Downloads 域 DownloadScheduler.cs#72，注释"t3 §3.2 状态表已有边 UI 按钮点亮前提"）** | **部分一致（IDM 字段/通知/Q 列齐全；Resume 钮=活死钮，下游就绪但 VM 未接线，注释过时自称"下游未提供"）** |
| 5 | GameSelect+GameAliasTable 选游戏流程/别名解析 | GameAliasTable 归一化+两级匹配（#57-106）；GameSelect 防抖+在途取消+回车挂起（#81-208）；与 DefaultGameService 关系：**MainShellVM#110 confirm 只 navigateToDetail 不 Bind**；DefaultGameService.Bind 唯一调用点=SettingsPageViewModel#324（设置页搜索才绑定） | **一致（代码与文档对齐）；存在设计断点：选游戏流程不写回默认游戏** |
| 6 | 死钮修复 ViewModelBase 侧（36ff177/9df149e） | RelayCommand RequerySuggested 转发（#28-32）。InvalidateRequerySuggested 显式调用点（VM 域）：DownloadsPageVM#135、Row#142、GameSelect#161、SphereHome#82。**⚠ 实锤不符：9df149e commit 声称"ViewModelBase.RaisePropertyChanged 统一传播（Pause/NextPage 等非恒定 CanExecute 随属性变化自动重查）"，但 git diff 证实该 commit 对 ViewModelBase 只加了 `using System.Windows.Input;`（#2），RaisePropertyChanged（#24-25）**不含** InvalidateRequerySuggested；且该文件此后无再改动（git log --follow 仅 526f9df 创建+9df149e 两 commit）** | **不符（commit 声明 vs 代码实现矛盾；using 成了未用 import=半应用修复残留）** |

---

## 三、测试覆盖矩阵

| 测试文件 | 被测 VM | 测试数 | 覆盖面 | 覆盖缺口 |
|---|---|---|---|---|
| Browse/WorkshopBrowsePageViewModelTests.cs | Browse VM | 11 | 千项分页/搜索/标签/作者/排序/翻页边界/全部页/重置/链式/不可变/Matches 谓词 | 全 |
| Browse/WorkshopBrowseRealSourceVMTests.cs | Browse VM | 4 | 真源加载成功/网络失败/失败族/空提示 | 全（t68 验收点覆盖） |
| Browse/BrowseRealSourceJourneyTests.cs | Browse VM+页面 | 1 | 真源渲染+下载入队 |
| Browse/WorkshopBrowseItemActionsTests.cs | Browse VM | 4 | 命令禁用态/详情传参/下载入队/独立构造 |
| Browse/WorkshopBrowseD9Tests.cs | BrowseItem+VM | 5 | 名字优先/占位图诚实/Sample 标志/当前游戏响应/真源标志 | 全（t67 D9.1 验收点） |
| Browse/BrowseItemActionsDesktopTests.cs | 页面级 | 2 | 按钮存在+命令链/顶栏快切+样本横幅 |
| Browse/WorkshopBrowsePageVirtualizationTests.cs | 页面+VM | 5 | 虚拟化不变量/AutomationId/默认 VM 绑定/帧计数接口/内部滚动器 |
| ModDetail/ModDetailPageViewModelTests.cs | ModDetail VM+解析器 | ~12 | API 依赖/错误重试/字段回退/回退失败/自引用+重复冲突/循环依赖/评论失败/评论计数/4 个解析器单测 | 缺：DownloadCommand 入队路径单测（在 Browse/Feature 侧间接覆盖） |
| ModDetail/ModDetailTryLoadTests.cs | ModDetail VM | ~6 | 样态横幅/TryLoad 真实化/Reload 用 CurrentId/失败诚实态/API 回退/双失败合计 | 全（t63/t70 验收点） |
| ModDetail/ModDetailStickyDownloadButtonTests.cs | 页面几何 | 1 | 下载钮不出界 |
| Downloads/DownloadsPageIdmViewModelTests.cs | Downloads+Row VM | 10 | 类别树分组/未知游戏兜底/游戏层过滤/目录过滤/通知文本来自总线/三档/Q 列排队序/活跃态"—"/steamcmd N/A/工具栏状态机 | 全（t46 验收点）；**缺：Resume 命令 Execute 行为断言（因其为文字降级，无法断言真实恢复）** |
| GameSelect/GameSelectPageViewModelTests.cs | GameSelect VM | 8 | 中英别名/即时反馈/原地更新/空串清空/回车挂起/幂等/网络失败兜底/无匹配诚实 | 全（1.x 四 bug 对策全覆盖） |
| Feature/DownloadRowExperienceTests.cs | Row VM | 2 | 速度/ETA/分段刷新+完成弹窗路径；暂停/恢复按钮状态机驱动 | 薄：2 例覆盖 Feature 级行体验 |
| **合计 13 文件** | | **~71** | | |

跨缺口（我子域未测但与子域相关）：BrowseNextPage/PrevPage 的 **UI 绑定刷新**（CanExecuteChanged 传播）无逻辑层测试（见四章隐患 2）；Resume 真实恢复旅程无测试（下游存在但 VM 未接线）；DeadButton/GoBackDeadButtonTests（2 例）在 qa 域非我子域。

---

## 四、健康度·遗留·技术债

### 4.1 空 catch/吞异常（Result<T> 显式传播铁律）逐处

| 位置 | 上下文 | 性质 |
|---|---|---|
| MainShellViewModel.cs#229-232 | LoadBrowseRealAsync catch-all | 注释称"VM 内已 ErrorMessage 双保险"——确实有（VM#227）但本层吞 ex.Message，诊断只剩 VM 的类型名 |
| MainShellViewModel.cs#190-193 | StartGame steam:// catch | 拉起失败=日志级静默（注释自述），无 Serilog 通道=完全无痕 |
| ModDetailPageViewModel.cs#284-287 | 字段级社区回退 catch | 注释"不覆盖主数据"——合理但失败无任何记录 |
| ModDetailPageViewModel.cs#352-355 | 循环检测 batch catch | 注释"不阻塞展示"——同上 |
| ModDetailPageViewModel.cs#401-404 | 评论 catch | CommentsStatus 只写"加载失败"丢异常类型（对照：LoadCommentsAsync#386-392 对 Result.Error 做了 switch 映射，自家 catch 却不做——同文件内不一致） |
| ModDetailPageViewModel.cs#300-303 | LoadDetailAsync catch-all | ErrorMessage 只含 `ex.GetType().Name`，丢 Message（对照 Browse#227 含 Message——同项目内口径不一致） |
| DownloadTaskRowViewModel.cs#186-190 | FireAndForget catch-all | 注释自认"不吞诊断仅防崩"，但无日志通道=实际吞掉 |
| GameSelectPageViewModel.cs#126-129 | OperationCanceledException | 在途取消=预期语义，合理 |
| GameSelectPageViewModel.cs#130-135 | 在线源 catch | 有状态提示（#134）——最诚实的吞法，可作模板 |
| SphereHomePageViewModel.cs#125-128 | BitmapImage 构造 catch | URL 构造失败=诚实空，合理 |

**结论**：10 处 catch，其中 3 处合理（取消/图片/在线兜底），7 处吞掉诊断且**无统一日志通道**（VM 域未见 Serilog 注入；建议 core 域给判据或注入 ILogger）。

### 4.2 TODO/FIXME

VM 域 **0 处真实 TODO/FIXME**（扫描命中全部为 `navigateToDownloads` 子串误匹配 Select-String 大小写不敏感的 "todo"——naviga**teToDo**wnloads）。但存在 3 处**过时注释**（比 TODO 更隐蔽）：
- DownloadTaskRowViewModel.cs#108-110：自称"下游未提供 ResumeAsync"——**实锤过时**（DownloadScheduler.cs#72 已存在）
- WorkshopBrowsePage.xaml.cs#13：自称"设计时 DataContext=合成千项"——实际空起步（#30-33）
- IWorkshopBrowseSource.cs#9（Steam 域，只读见）：自称"生产走 StoreSearchWorkshopBrowseSource"——实际生产接线 CommunityWorkshopBrowseSource（t68）

### 4.3 死代码/残留

- `DownloadTaskRowViewModel.MarshalToUi`（#193-201）：private static，定义处零调用（mar 由 DownloadsPageVM#146-149 自做）——**纯死代码**
- `ViewModelBase.cs#2 using System.Windows.Input`：未使用 import（9df149e 半应用修复残留，编译告警陷害 warnaserror 门的潜在风险）
- `WorkshopBrowseItem.SampleData`（#63-95）：生产不调用，测试共用——保留合理但应在注释标"仅测试/基准"
- `ModDetailPageViewModel` ctor 示例 Title/Dependencies（#192-193）：IsSampleMode 横幅标注的受控兜底
- `RelayCommand` 双构造（#13-22）：0 参重载包装 1 参——合理非死

### 4.4 耦合问题

- **VM→View 耦合**：ModDetailPageVM 直接暴露 `System.Windows.Visibility`（#148-153 HasErrorVisibility/HasConflictsVisibility）；DownloadsPageVM 直接构造并 ShowDialog `DownloadCompleteDialog`（#157-162）——Views 域类型泄漏进 VM，MVVM 分层债
- **手工装配 vs DI 混合**：MainShellVM 内 `new DefaultGameService`（#116）、`new StoreSearchClient`（#206）、`new ThemeService`（#205）、`new CommunityWorkshopBrowseSource`（#226）与 AppHost 服务定位并存，装配策略不统一
- **async void 命令模式**：DownloadItemCommand（Browse#323-325）、DownloadCommand（ModDetail#195）、OnDebounceTick（GameSelect#92）——async lambda 进 RelayCommand=async void，未观测异常冒应用级（FireAndForget 的 catch 只包了 Row 三个命令，Browse/ModDetail 的下载命令未包）
- **广播**：DownloadsPageVM.OnSnapshotAsync（#138）每个快照重算 QueueText 全表 O(n)——行数大时需观察

### 4.5 命令绑定有效性隐患（死按键风险——用户级硬纪律）

1. **ViewModelBase 无 CanExecuteChanged 传播**（二章条目 6 实锤不符）：Browse 分页命令 NextPage/PrevPage 的 canExecute 依赖 CurrentPage/TotalPages（#300-301），Rebuild 里 SetProperty 改这两个值（#115-127）但**不触发 InvalidateRequerySuggested**——启用态刷新依赖 WPF 自动 requery（焦点/键盘输入时机），存在停初始禁用态风险，**与 9df149e 修复的 t62 GoBack 死钮同根族**。同族暴露面：Browse 全过滤/分页命令、ModDetail ReloadCommand（IsLoading 改变 #209/#306 同样无触发；仅 WPF 自动 requery 兜底）
2. **Resume 钮=活死钮**（一章 4b）：canExecute=Paused 时可用（#85），点击只改 StateText 文本（#117）——按钮 enabled 且有反馈但功能不真实，违反"每个按键必须真实有效"
3. 显式重查已就位的（无隐患）：Downloads 工具栏（#135 选中变化即刷）、Row Apply（#142 帧级刷）、GameSelect（#161 更新即刷）、SphereHome（#82 绑定变化即刷）

### 4.6 总体健康度

结构清晰（record 不可变 + Result<T> 显式传播主链路 + 诚实降级纪律贯穿）；测试 71 例覆盖面厚（尤其 1.x 学费对策和 t63/t67/t68/t70 验收点）；主要债集中在**异常消费层（7 处吞诊断无日志）**和**两处半接线（ViewModelBase 传播、Resume 文字降级）**。

---

## 五、2.1 新闻模块复用分析（仅 VM 域视角）

### 5.1 Browse VM 模式可复用程度（约 70-80% 可直接照抄）

可直接复用：
- 加载状态机：IsLoading 防重入（#178-184/#192）+ ErrorMessage/HasError 双属性（#163-176，**HasError 显式 RaisePropertyChanged 是 t68 实测横幅不现的修复经验**——新闻错误横幅必抄）
- 失败语义映射：MapErrorMessage SteamError→中文（#236-247）——新闻源若复用 SteamError 族可直接照抄
- 不可变条目 record + FromEntries 真源工厂（WorkshopBrowseItem#14-55）——新闻条目照抄此模式（含"未解析字段=诚实 0/空，不造假"）
- 筛选链 Rebuild（#389-423）与索引桥（#78-97）——新闻按游戏/日期筛选可照抄
- 顶栏当前游戏订阅链（#331-347，DefaultGameService.PropertyChanged→文本刷新+命令重查）——新闻分区按游戏过滤必抄

需改造：
- **分页**：Browse 是一次全量拉 50（#197-201 请求一次 Page=1），NextPage/PrevPage 是**本地切片**（#417-419）非远端翻页。新闻时间序列长，需改远端续页（IWorkshopBrowseSource 契约已带 Page/PageSize 参数，VM 侧要改成翻页触发加载）
- **搜索防抖与在途取消**：Browse 搜索是纯本地同步（#389-397 即时）；新闻搜索若走在线源应抄 **GameSelect 的防抖 350ms + CTS 在途取消模式**（GameSelect#92-152），而非 Browse 的本地模式
- **缓存**：VM 侧无缓存层；缓存弹道在 Steam 域源内——新闻缓存策略需与 steam-net 域定（建议照 Steam 域 AsyncCache 弹道，VM 不自建）

### 5.2 收藏状态机

**现有我域 VM 无收藏/订阅标记状态。**最接近的三种两态参考：
- 行级去重布尔 `NotifiedComplete`（Row#76-80，set/init 双向）——最简单的"已/未"标记，但无持久化
- `DefaultGameService.Current`（有/无两态 + INotifyPropertyChanged + JSON 持久化，Load/Bind 在 App/Games 域#Load/Bind）——**收藏状态机的最佳模板**（变更广播+持久化+订阅方刷新一条龙）
- `IsSampleMode`（#89 计算两态）——派生态模板
收藏需新增：两态+持久化（照 DefaultGameService 的 JSON 文件方案）+订阅广播；库收藏实现在 LibraryPageViewModel（sysfeat-B 域，未盘点，建议跨域对齐接口）。

### 5.3 新闻→关联 mod 一键下载（入队契约复用）

当前 VM 侧入队契约四件套（全部现成可复用）：
1. `IDownloadQueue.EnqueueAsync(DownloadTask task)`——接口定义在 **Swdm2.Downloads 域**（Queue/IDownloadQueue.cs#12，入队自动 Pending→Queued）
2. `DownloadTask` 构建（Core 域）：`new DownloadTask(DownloadTaskId.New(), workshopItem, app, paths.WorkshopContent(app)) { Provider=DownloadProvider.SteamCmd, TotalBytes=item.FileSize }`——样板 MainShellVM#127-133 / ModDetail#417-421
3. 行注册：`new DownloadTaskRowViewModel(task, provider, scheduler)`（provider=IDownloadProvider / scheduler=DownloadScheduler，均 Downloads 域接口，Row ctor#97-114）+ `_downloads.RegisterRow(row)`（DownloadsPageVM#85-91，须 Dispatcher.Invoke）
4. 入队后跳转回调 `navigateToDownloads`（Action）

新闻 VM 复用需要什么：
- 新闻条目 record 必须携带 mod 关联（PublishedFileId + AppId）——若新闻无 mod 关联但想下载本体/媒体，需 Downloads 域确认 HTTP 直链路径（HttpDirectProvider 已存在于 Providers/HttpDirectProvider.cs#78-79）
- 新闻 VM 构造注入同四件套（queue/provider/scheduler/downloads VM 引用）+ downloadTaskFactory 委托（照 MainShellVM#122-133 模式）
- 若与 IA 重构支柱①（游戏为中心）合并：新闻 VM 应参数化 appId（照 Browse 顶栏订阅 DefaultGameService 而非硬编码 550）

### 5.4 位置与命名建议

- **位置**：`swdm2/src/Swdm2.App/ViewModels/` 根目录平铺（项目现有惯例无子目录），与 Browse 并列
- **命名**：`NewsPageViewModel.cs`（列表 VM，照 Browse 模式）+ `NewsItem.cs`（record，照 WorkshopBrowseItem.cs，含 FromEntries 工厂 + 来源标注）；详情/阅读页可选 `NewsDetailPageViewModel.cs`（照 ModDetail 的加载链+字段来源标注模式）
- 若 2.1 IA 重构确定"游戏为中心分区"：建议 `GameNewsViewModel`（DefaultGameService 驱动 appId，复用 5.1 订阅链），与 Browse/价格同分区参数化
- 配套真源接口（INewsSource）建议放 Steam 域照 IWorkshopBrowseSource 契约（Result<IReadOnlyList<NewsItem>,SteamError> FetchAsync(query,ct)），VM 侧 LoadFromSourceAsync 照抄

---

## 六、跨域议题（提交 sysfeat-lead 转交）

1. **→ dl-kernel**：DownloadScheduler.ResumeAsync 已存在（DownloadScheduler.cs#72，注释自称"UI 按钮点亮前提"）但 DownloadTaskRowViewModel.OnResume（#116-117）仍文字降级且注释自称"下游未提供"——**Resume 钮活死钮**，违反按键纪律；需两域协同接线（VM 调 scheduler.ResumeAsync(Id)，照 RetryCommand#112 的 FireAndForget 模式），并修过时注释
2. **→ gui**：ModDetailPageVM 暴露 System.Windows.Visibility（#148-153）、DownloadsPageVM 构造 ShowDialog DownloadCompleteDialog（#157-162）=VM→View 耦合；建议转 bool+事件由 View 侧弹窗（需 gui 域配合改绑定，属 2.1 重构项）
3. **→ sysfeat-B（服务层）**：DefaultGameService.Bind 唯一调用点=SettingsPageViewModel#324，GameSelect 确认流（MainShellVM#110）不 Bind——**Browse 顶栏"切换游戏"选完游戏当前游戏文本不变**（流程断点）；2.1 IA 重构"选游戏即分区"应让 GameSelect 确认即 Bind。另请确认：MainShellVM 手工 new 四服务（#116/#205-207/#226）与 AppHost DI 的混合装配策略归属
4. **→ steam-net**：IWorkshopBrowseSource.cs#9 注释称"生产走 StoreSearchWorkshopBrowseSource"与实际 CommunityWorkshopBrowseSource 接线（t68）漂移；社区源"200+30 条目"口径+新旧 HTML 双套解析（旧 TagsFilterForm/新 SSR loaderData，见既往研究记忆）的版本兼容风险归属
5. **→ core**：Result<T> 显式传播铁律 vs VM 域 7 处吞诊断 catch（四章 4.1）无日志通道——需判据或 ILogger 注入方案
6. **→ qa**：R16 按钮扫描（已列发布门强制项）建议增测：Browse 分页/过滤钮的**UI 绑定刷新**（CanExecuteChanged 传播缺口，四章 4.5-1）+ 下载 Resume 钮真实恢复旅程；二者均无逻辑层/桌面测试守护

---
附：git 证据——9df149e diff（ViewModelBase 仅 +1 行 using）；62bcc90=t70；a93f5c5=t67；4989904=t68；925d0d9=2.0.2 origin/main。本轮全程只读，无任何文件写入/commit。
