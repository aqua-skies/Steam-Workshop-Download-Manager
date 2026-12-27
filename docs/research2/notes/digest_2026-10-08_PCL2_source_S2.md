# PCL2 源码实现原理研究 · S2 part（mod 库管理 + 游戏库与 IA）

> 对象：`C:\Users\Lenovo\Desktop\程序设计\PCL2_ref`（只读克隆，VB.NET + WPF）
> 主代码目录：`Plain Craft Launcher 2\`（路径含空格）
> 复核基线：`docs/research2/pcl2_pages.md` 与 `docs/research2/pcl2_modules_controls.md`（二手结论，其源码路径标注为 `C:\tmp\PCL2\PCL-Community_PCL2\`，即 PCL 社区版；本克隆为更早的官方版快照，部分控件/页面命名不同）
> 纪律：PCL2_ref 全目录只读未改；参数类结论一律标「待重标定」；本文件为 S2 唯一产出文件。

---

## 一、二手结论逐条复核表

### 1.1 双栏页面架构（MyPageLeft 左导航 + MyPageRight 右内容）与页面在 FormMain 中的注册/切换组织

**判定：符合（核心机制全部属实；一处细节需更正）**

源码证据：
- `Controls/MyPageLeft.vb:1-2` — `Public Class MyPageLeft : Inherits Grid`。`AnimatedControl As String`（:6-13），注释明确「需要在 Loaded 之后才能获取到控件，所以不能用 Binding 直接绑定（#6664）」；`GetAllAnimControls`（:86-90）用 `FindName(AnimatedControl)` 解析字符串名，不是 Binding。XAML 用法见 `Pages/PageInstance/PageInstanceLeft.xaml:4` — `AnimatedControl="PanItem"`（字符串名，非 Binding 表达式）。
- `Controls/MyPageRight.vb:1-2` — `Public Class MyPageRight : Inherits AdornerDecorator`。`PanScroll As String`（:6-15，同样的字符串名设计，同样引 #6664）。
- `FormMain.xaml:154-167` — `PanMain` 内两个 `Border`：`PanMainLeft`（左容器）与 `PanMainRight`（右容器），切换靠改 `Child`。外层 Border 均 `Grid.IsSharedSizeScope="True"`（:159、:163）。
- `FormMain.xaml:120-131` — 顶部全局导航 = `PanTitleSelect` 内 5 个 `MyRadioButton`：启动(Tag 0)/下载(1)/联机(2)/设置(3)/更多(4)。
- `FormMain.xaml:133-137` — 次页面标题栏 `PanTitleInner`（返回按钮 `BtnTitleInner` + 名称 `LabTitleInner`），默认 `Visibility="Collapsed" Opacity="0"`。
- 注册/切换组织：`FormMain.xaml.vb:1164-1205` `PageType` 枚举（Launch=0/Download=1/Link=2/Setup=3/Other=4/InstanceSelect=5/TaskManager=6/InstanceSetup=7/ResourceDetail=8/HelpDetail=9）；`:1210-1231` `PageSubType` 枚举（「其数值必须与 StackPanel 中的下标一致」）；`:1268-1299` 状态字段 `PageCurrent/PageLast/PageCurrentSub/PageStack`；`:1393-1488` `PageChangeActual` 按 `PageType` 分发到 `PageChangeAnim(FrmXxxLeft, FrmXxxLeft.PageGet(SubType))`；`:1342-1370` `PageChange` 同时同步顶部/左栏的勾选 UI（`CType(FrmInstanceLeft.PanItem.Children(SubType), MyListItem).SetChecked(True, True, ...)`）。
- 页面单例：`PageInstanceLeft.xaml.vb:35-56` `PageGet` 懒加载（`If FrmInstanceOverall Is Nothing Then FrmInstanceOverall = New PageInstanceOverall`），`PageDownloadLeft.xaml.vb:20-44` 同 pattern（6 个下载子页）。

**差异记录（保留，不删原结论）**：
- 二手文档代码示例为 C# 且写 `AnimatedControl="{Binding ElementName=PanList, Mode=OneWay}"`（`pcl2_pages.md` §0 证据块）；本克隆为 VB.NET 且 `AnimatedControl` 是**字符串名属性 + FindName 解析**（`MyPageLeft.vb:6` 注释明说不能用 Binding）。机制效果一致（进入动画作用于指定容器），但实现方式不同——二手把社区版的 Binding 写法误当作通用事实。SWDM 移植时两种方式都可，字符串名+FindName 更简单且规避 Loaded 时序问题。
- 二手称页面注册在 `ModMain.cs` 约 70 个静态字段（`pcl2_modules_controls.md` §3.3）；本克隆的页面单例字段在 `ModMain.vb`（54KB），未逐字核对 70 个，但 `FrmInstanceOverall/FrmInstanceMod/...` 模块级单例模式与 `PageGet` 一致，机制属实。

### 1.2 页面切换两段式时序（旧页退出→交换→新页进入，110/130ms+30ms 量级）

**判定：符合（数值精确命中）**

源码证据：
- `FormMain.xaml.vb:1489-1540` `PageChangeAnim`：
  - 先 `AniStop("FrmMain LeftChange")` + `AniStop("PageLeft PageChange")`（:1490-1491，防止子页切换动画与主页切换叠加导致 `PageOnEnter` 被多次触发）。
  - `AniControlEnabled += 1`（:1492）→ 旧左页 `TriggerHideAnimation()` + 旧右页 `PageOnExit()`（:1499-1500）→ `AniControlEnabled -= 1`（:1501）。
  - 左：`AaCode(... , 110)` 换 `PanMainLeft.Child`、`Opacity=0`（:1504-1513）→ `AaCode(..., 30, True)` `Opacity=1` + `TriggerShowAnimation()`（:1514-1519），动画名 `"FrmMain PageChangeLeft"`。右同理（:1521-1539，动画名 `"FrmMain PageChangeRight"`），注释：「延迟触发页面通用动画，以使得在 Loaded 事件中加载的控件得以处理」。
- 子页面级切换：`PageInstanceLeft.xaml.vb:73-90` `PageChangeRun` 与 `PageDownloadLeft.xaml.vb:61-80` 完全同构 — `AniStop("FrmMain PageChangeRight")` → `PageOnExit()` → `AaCode(..., 130)` 交换（`PageOnForceExit()` + `Child=新页` + `Opacity=0`）→ `AaCode(..., 30, True)` `Opacity=1`+`PageOnEnter()`，动画名 `"PageLeft PageChange"`。
- 防雪崩：`PageChangeActual`（:1395/1486）、`PageChangeAnim`（:1492/1501）、`PageInstanceLeft.PageChange`（:63-71）全部 `AniControlEnabled += 1 ... Finally -= 1` 包裹。

**对照结论**：二手「110/130ms+30ms 量级」准确——主页切换 110ms+30ms(after)，子页切换 130ms+30ms(after)。所有时长（110/130/30/100/120/180/250/300/350 等）移植到 SWDM 一律**待重标定**（先问「能否更短」）。

### 1.3 列表放弃 ItemsControl 虚拟化改手工列表 + SharedSizeGroup 跨项对齐

**判定：符合（机制全部属实；两个名字差异 + 一个无法验证项）**

源码证据：
- 手工列表：`PageInstanceMod.xaml:34` — `<StackPanel Margin="20,48,18,22" Name="PanList" />`（在 MyCard 内的裸 StackPanel）；`PageInstanceMod.xaml.vb:132-152` `RefreshUI` — `AniControlEnabled += 1` → `PanList.Children.Clear()` → 逐个 `PanList.Children.Add(Item)`（Item 来自 `ModItems` 缓存）→ `AniControlEnabled -= 1`。搜索结果/筛选同样走整表重排。
- 全仓 grep `VirtualizingPanel.IsVirtualizing` / `ItemsControl`：**0 命中**（`Plain Craft Launcher 2\` 下全部 .xaml）。即本克隆中完全不存在 ItemsControl/虚拟化列表。
- SharedSizeGroup 跨项对齐：
  - `Pages/PageDownload/Resource/MyResourceItem.xaml:54/62/66` — `SharedSizeGroup="ItemVersion"` / `"ItemTime"` / `"ItemSource"`（社区资源项的版本/时间/来源三列跨项对齐，依赖外层 `Grid.IsSharedSizeScope`）。
  - Scope 链：`FormMain.xaml:159/163`（PanMainLeft/PanMainRight 外层 Border）+ `PageInstanceMod.xaml:10`（`PanMain`）+ 设置页的 `"Name"/"Name1"` 分组（`PageSetupLaunch.xaml:14` 等，设置项标签列对齐）+ 按钮组 `"Button"` 分组（`PageInstanceMod.xaml:15-19/45-47` 等）。
- 手工列表的性能兜底（二手未充分强调，权作补充）：`MyLocalModItem.xaml.vb:171-204` — `Checked` 动画分支判定 `IsVisibleInForm()`，不可见时直接设终值并 `AniStop`（注释「不在窗口上时直接设置」）；`RectBack`/`RectCheck`/`ButtonStack` 均为**懒创建属性**（:220-293，首次访问才 new 并 Insert 到 Children）。

**差异记录（保留）**：
1. 二手称「唯一例外是日志页的 `RichTextBox` 虚拟化」（`pcl2_pages.md` §0/§1.5，引 `PageLogRight.xaml`）——本克隆**不存在** PageLogRight/PageLog 文件，该例外无法在本克隆验证，属社区版新增内容。在本克隆范围内，结论比二手更强：完全零虚拟化控件。
2. 跨项对齐控件名差异：二手引 `MyCompItem.xaml`（CompItemVersion/LabDownload/CompItemTime/CompItemSource 四组）；本克隆对应控件为 `MyResourceItem.xaml`（ItemVersion/ItemTime/Source 三组）。机制一致，控件更名/精简。
3. 二手称 `PageDownloadLeft.xaml` 287 行/17 导航项/3 分组；本克隆 `PageDownloadLeft.xaml`（12KB）为 6 个子页（下载/Mod/整合包/数据包/资源包/光影），`PageDownloadLeft.xaml.vb:20-44` `PageGet` 6 个 case。规模差异=版本快照差异，机制（左栏 RadioBox 导航 + PageGet 懒单例 + PageChangeRun 130+30ms）完全一致。

### 1.4 懒加载：LazyLoadBehavior / InitLate 懒绑 / 不可见跳过

**判定：符合（三种机制全部在源码中确认）**

源码证据：
- **LazyLoadBehavior**（`Controls/Behaviors/LazyLoadBehavior.vb`，46 行）：`OnFirstEnterScrollViewerViewport(obj, Action)` 附加属性（:6-8）；`LayoutUpdated` 处理器（:19-35）三重判定——`RenderSize.Width > Epsilon`、`IsVisible`、元素与父 ScrollViewer 的 viewport 矩形相交（`TransformToAncestor(Scroll).TransformBounds(...)` 与 `Rect(0,0,ViewportWidth,ViewportHeight)` `IntersectsWith`）——命中后 `Handled=True` → 执行 Action → `RemoveHandler`（一次性）。
- **MyVirtualizingElement**（`Controls/MyVirtualizingElement.vb`，70 行）：占位控件，构造时 `LazyLoadBehavior.OnFirstEnterScrollViewerViewport(Me, AddressOf Init)`（:7/37）；`Init()`（:13-23/43-53）调用 `Initializer()` 生成真控件并在父 Panel **原位替换**（`Children.RemoveAt(CurrentIndex)` + `Children.Insert(CurrentIndex, Element)`，保持索引）；`TryInit`（:60-68）强制实例化（被 `MyPageLeft.vb:33` 在播进入动画前调用，确保占位项已实体化）。
- **InitLate 懒绑（菜单虚拟化）**：`MyListItem.xaml.vb:499` `Public ContentHandler As Action(Of MyListItem, EventArgs)`；`:546-551` `RefreshColor`（MouseEnter/Leave/Down/Up 触发）首段注释「菜单虚拟化检测」——首次鼠标交互时才调用 `ContentHandler(Me, e)` 并随即置 `Nothing`。`MyLocalModItem.xaml.vb:450-455` 的 `InitLate` 同构（触发 `ButtonHandler` 绑定按钮组后置 Nothing，被 `RefreshColor` 与滑动多选 `Button_MouseSwipe` 调用）。
- **不可见跳过（内容级）**：`MyLocalModItem.xaml.vb:319-327` 构造函数注册 `LazyLoadBehavior.OnFirstEnterScrollViewerViewport(Me, AddressOf FirstEnterScrollViewerViewport)`；`:328-329` `Refresh()` — `If Not HasEnteredViewport Then Return`，注释「避免在未显示时因为资源更新而加载内容」。即标题/描述/Logo/Tag 等重内容只在首次进入滚动视口才加载。
- **卡片折叠懒加载**：`PageSelectRight.xaml.vb:83-91` — 特定卡片 `NewCard.IsSwapped = True`（默认折叠）+ `MyCard.StackInstall(NewStack, 0, CardTitle)`（展开时才填充）；`:90-91` 单卡强制展开兜底。

**补充（二手未细说）**：PCL2 的「懒加载」是**三档叠加**——视口档（LazyLoadBehavior/MyVirtualizingElement）、交互档（ContentHandler/InitLate 首次悬停才绑菜单按钮）、内容档（MyLocalModItem.Refresh 进视口才填内容）。SWDM 移植时应按内容重量选档，不必三档全做。

---

## 二、mod 库管理实现机制（文件/类/方法级）

### 2.1 领域模型 `LocalResourceFile`（`Modules/Resource/LocalResourceFile.vb`，277 行）

| 成员 | 位置 | 作用 |
|---|---|---|
| `File As FileInfo` | :11-17 | 本地文件信息（构造：FileInfo 或 FullName） |
| `IsEnabled` | :22-26 | 扩展名 ∈ {`.jar`,`.zip`,`.litemod`} 即启用；`.disabled`/`.old` 后缀=禁用 |
| `EnabledName` / `EnabledFullName` | :30-42 | 剥离 `.disabled`/`.old` 的规范化键（选择/去重主键） |
| `Display`/`Description`/`Version` | :57-105 | 可读信息，写时校验（过滤 "modname"/"name" 垃圾值），可被 `ProjectVersion` 回填 |
| `Project`/`ProjectVersion`/`UpdateFile` | :114-142 | 联网信息；setter 触发 `OnUpdate` 事件 → UI 项 `Refresh`（`PageInstanceMod.xaml.vb:104`） |
| `ChangelogUrls`/`OnlineDataLoaded` | :147-151 | 更新日志地址（双源各一）/ 联网完成标记 |
| `HasUpdate` | :179-183 | `Not 隐藏功能开关 AndAlso Not 版本级禁止更新 AndAlso UpdateFile IsNot Nothing`（两级设置门控） |
| `CurseForgeHash` | :188-238 | MurmurHash2（种子 1，跳过 tab/lf/cr/space 字节），缓存 `Cache\ModHash.ini` 键=`{EnabledFullName}-{LastWriteTime}-{Length}-C` 的稳定哈希 |
| `ModrinthHash` | :243-261 | SHA1，缓存键后缀 `-M` |
| `ToJson`/`FromJson` | :156-174 | 网络信息 JSON 序列化（缓存用） |

### 2.2 两段式加载器 `LocalResourceLoaders`（`Modules/Resource/LocalResourceLoaders.vb`，349 行）

**本地扫描 `LocalResourceLoader`**（:4）`LoaderTask(Of String, List(Of LocalResourceFile))`，输入=mods 文件夹路径。`LocalResourceFileLoad`（:5-102）：
1. `PageInstanceMod.UpdatingInstanceModFolders` 含本路径则自旋等待（:10-22，防 mod 更新与列表扫描竞争，可取消）。
2. `DirectoryUtils.EnumerateFiles(Input, True)` 枚举；Forge 1.13- 且子文件夹名=版本号时才加载子文件夹（:28-36 特例）；扩展名白名单（:37-45：jar/zip/litemod ± .disabled/.old）。
3. 同名启用/禁用去重（:73-82，忽略禁用那份），按 `File.Name` 排序（:88），`Loader.Output = ModList`（:92）。
4. 启动联网加载器（:96）：`LocalResourceOnlineLoader.Start((ModList, Cache, Instance.Version), IsForceRestart:=True)`。

**联网检查 `LocalResourceOnlineLoader`**（:105）`LoaderTask(Of (ModList, Cache, Target), Integer)`。`LocalResourceOnlineLoad`（:106-347）：
- 缓存：`Cache\LocalMod.json`（:51-66），版本号校验 `Versions.LocalModCacheVersion`；缓存键=`ModrinthHash & VanillaName & ModLoaders`（:113）；**6 小时 TTL**（:117：`Date.Now - CacheTime < New TimeSpan(6,0,0)` 则跳过联网）。
- 双源并行：Modrinth 线程（:132-208）sha1 `version_files` POST → `projects` 批量 → `version_files/update_individual` POST；CurseForge 线程（:210-324）MurmurHash2 `fingerprints/432` POST → `mods` 批量 → `latestFilesIndexes` 过滤（加载器 flag 匹配 + MC 版本精确匹配 + MaxBy 版本）→ `mods/files` 批量。两线程 `RunInNewThread`，主线程 `Do Until EndedThreadCount = 2`（:326-329）。
- 更新判定：`ProjectVersion.ReleaseDate >= UpdateFile.ReleaseDate` 或同 hash 则不算（:190/:306）；loader 集合必须 `SequenceEqual`（:188）或一致（:294），防止推荐错加载器版本；**不向下扩展 MC 小版本**（:124 注释：防止 1.16.5 的 mod 被「降级」到 1.16.2 修补版）。
- 双源同文件合并：`ChangelogUrls.Add` + `DownloadUrls.AddRange`（:192-199/:308-314，Modrinth 优先）。
- 结果写回：`OnlineDataLoaded = Not IsFailed`（:336，任一源失败整批标记未完成→下次重查）；写缓存（:339）；UI 刷新——若当前在「可更新」过滤器则 `RefreshUI()` 同步列表（#4677），否则仅 `RefreshBars()` 更新计数（:342-346）。

**文件夹增量触发 `LoaderFolderRun`**（`Modules/Base/ModLoader.vb:741-789`）：以 `(FolderPath+ExtraPath, LastCheckTime)` 字典记录上次检查态；`RunOnUpdated`=时间戳未变则跳过（返回 False）；`GetActualLastWriteTimeUtc` 递归 MaxDepth 取子目录最大写入时间；`ForceRun`=强制；`UpdateOnly`=只刷新检查时间不执行；`WaitForExit`=阻塞等。`PageInstanceMod.LoaderRun`（`PageInstanceMod.xaml.vb:61-63`）即 `LoaderFolderRun(LocalResourceLoader, Instance.PathIndie & "mods\", Type)`。

### 2.3 页面 `PageInstanceMod`（`Pages/PageInstance/PageInstanceMod.xaml.vb`，839 行 + XAML 79 行）

**加载链**：`LoaderInit`（:55-57）`PageLoaderInit(Load, PanLoad, PanAllBack, Nothing, LocalResourceLoader, AddressOf LoadUIFromLoaderOutput, AutoRun:=False)` — 手动启动；`PageOther_Loaded`（:7-26）每次进入页面：`ScrollToHome` + `SelectedMods.Clear` + `ReloadModList(RunOnUpdated)` + `ChangeAllSelected(False)`，全部包在 `AniControlEnabled` 内；非重复部分注册 `FrmMain.KeyDown`（Ctrl+A 全选，#4311：监听 FrmMain 而非自身，因进入页面后需先点右侧控件才能获焦）。
- `LoadUIFromLoaderOutput`（:76-99）：`Output.Any()` → 列表/空态二态；`ModItems`（:72，`ConcurrentDictionary(Of String, MyLocalModItem)`，键=EnabledName）重建；`Filter=All` + `SearchBox.Text=""`（#3124：会触发刷新，须在 ModItems 更新之后）+ `RefreshUI`。
- `McModListItem`（:100-107）：创建项时 `AniControlEnabled +=1` 包裹；`AddHandler Entry.OnUpdate, Sub() RunInUi(AddressOf NewItem.Refresh)` — 联网结果回来时项就地刷新。
- `McModContent`（:108-127）：按钮组=详情/打开/启用禁用/删除 4 个 `MyIconButton`；`Click` → `ss.Checked = Not ss.Checked`；`MouseRightButtonUp` → 详情。

**刷新 `RefreshUI`/`RefreshBars`**（:132-248）：
- `RefreshUI`：筛选+搜索结果 → `PanList` 手工 Clear/Add；`SelectedMods` 联动清理已不显示项。
- `RefreshBars` 顶栏：`BtnFilterAll/CanUpdate/Enabled/Disabled` 各带计数（`$"可更新 ({UpdateCount})"` 等），计数为 0 或非当前过滤时 `Collapsed`。
- 底栏（多选操作栏 `CardSelect`）：`bottomBarShownCount` 状态机（:209-247）——仅「从 0 增到 >0」播出现动画（三段 Y 关键帧：-27 OutFluent 120ms → +3 InoutFluent 150ms@120 → -1 InoutFluent 90ms@270），「继续增」只更新文案；隐藏只在 0 边界播一次（90ms 淡出+Y-10 后 `Collapsed`）；`AniControlEnabled ≠ 0` 时 `AniStop` + 直接设终态（:235-247，动画与批量重建严格隔离）；`PanListBack.Margin` 底边距 15↔95（:207）。

**批量操作**：
- 启用/禁用 `EDMods`（:458-525）：扩展名互换（`.disabled`/`.old`）= `FileUtils.Move` 重命名；同存冲突时 hash 比对弹窗（:474-479）；成功后 LoaderOutput/SearchResult/ModItems/PanList **四处就地替换**实体（:496-516，`NewItem.UpdateLayout()` #7861）；失败（文件占用）→ 红色 Hint + 强制重扫（:521-522）。
- 更新 `UpdateMods`（:538-659）：首次或 ≥15 个弹风险警告弹窗（`Settings.Set("HintUpdateMod", True)` 记忆不再提醒，:540-546）；文件名差异段剥离（前导/后导相同段移除，防 1.2-forge-2 误替换，:556-578）；`LoaderCombo`（`LoaderDownload` 下载 ProgressWeight=`Count*1.5` + 替换旧文件 LoaderTask，:586-610）；`UpdatingInstanceModFolders.Add(PathMods)` 防重入（:650）；`LoaderTaskbarAdd` + `BtnExtraDownload.ShowRefresh()` + `Ribble()` 波浪反馈（:652-654）；完成后按数量分级 Hint。
- 删除 `DeleteMods`（:666-725）：`FileUtils.Delete(path, Not IsShiftPressed)`（Shift=永久删，否则回收站）；**就地 UI 移除**（SelectedMods/Output/SearchResult/ModItems/PanList 五处，:693-699）；全删完才整表 reload（:705-706）。
- 安装 `InstallMods`（:286-331）：扩展名白名单 jar/litemod/disabled/old；回收站路径拦截（错误文件名）；目标实例判定（当前在 InstanceSetup 用 `PageInstanceLeft.Instance`，否则 `McInstanceSelected`，:297-301）；复制后如在 mod 管理页则 `ForceRun` 刷新。
- **下载入口（跨页参数预置，D5 关键）**（:336-341）：`PageResource.TargetInstance = PageInstanceLeft.Instance` + `TargetName = SearchBox.Text` → `FrmMain.PageChange(PageType.Download, PageSubType.DownloadMod)` — 全局下载页带着当前实例的版本/加载器上下文打开。
- 搜索 `SearchRun`（:809-835）：多字段加权（Display/FileName=1.0、Version=0.2、Description=0.4、Project 译名/原名=1.0、Tags=0.2）→ `Search(QueryList, Text, MaxBlurCount:=6, MinBlurSimilarity:=0.35)`。
- 强制刷新 `Refresh()`（:41-53）：三重缓存清理（`ResourceProject.Cache`/`ResourceVersion.ProjectFilesCache`/删 `LocalMod.json`）+ `ReloadModList(True)` + `FrmInstanceLeft.ItemMod.Checked = True`（左栏选中态同步，IRefreshable 模式）。
- 详情 `Info_Click`（:737-778）：`Project` 非空 → `PageChange(PageType.ResourceDetail, Additional={Project, New List(Of String), VanillaName, ModLoaders, Mod})`（**次页面带对象参数跳转**）；否则弹本地信息 + mcmod.cn 百科搜索（驼峰切 `+` 拼接搜索词）。

### 2.4 项控件 `MyLocalModItem`（`MyLocalModItem.xaml` 56 行 + `.vb` 537 行）

- 布局：6 列 4 行 Grid，高 44（XAML:5-20）；Logo 34px 圆角 6 裁剪 + `FallbackSource=NoIcon.png`；标题行 4 列（Title/Subtitle/更新按钮/Extend）配合三级压缩（`PanTitle_SizeChanged`：舒展→压 Subtitle→压 Title，:489-535，#4465）。
- 勾选动画（:165-209）：`RectCheck`（宽 5 竖条）从 0 长到 32：前 40% 200ms OutFluent + 后 60% 300ms OutBack；标题颜色同步动画（启用→ColorBrush2 / 禁用→ColorBrush5）；**`IsVisibleInForm()` 判定，不可见直接设终值**（:171/190-204）；动画名 `"MyLocalModItem Checked " & Uuid`（实例级隔离，可独立打断）。
- 悬停反馈 `RefreshColor`（:411-447）：`time = If(IsMouseOver, 120, 180)`；ButtonStack 延迟 70% 后 30% 渐现 + `ColumnPaddingRight` 从 4 展开到 `5 + Buttons.Count * 25`（文字先推开、按钮再出现）；RectBack 背景 0.996⇄1.0 呼吸 + 按下变色更深一档；动画名 `"LocalModItem Color " & Uuid`。
- 滑动多选 `Button_MouseSwipe`（:121-141）：共享 `SwipeStart/SwipeEnd/Swiping/SwipToState`，MouseEnter/Leave/Up 时改范围并批量 `Item.Checked = SwipToState`；`Swiping` setter 联动 `FrmInstanceMod.CardSelect.IsHitTestVisible = Not value`（滑动期间底部栏防误点）。
- 更新提示 `Refresh`（:328-409）：`BtnUpdate` 显现 + `GetUpdateCompareDescription()`（当前版本 vs 最新版本 + 相对时间差，:297-316）；点击更新按钮=弹确认（更新/查看更新日志/取消三选，:478-486）；右键更新按钮=打开双源更新日志（:458-475）。

### 2.5 相关周边

- `PageInstanceModDisabled`（`.vb` 19 行）：不可装 mod 的实例显示的空态替代页（按钮：去下载 / 去版本选择）。
- `Modules/Resource/ResourceProject.vb`（36KB）/`ResourceVersion.vb`（23KB）/`ResourceSearcher.vb`（31KB）：社区资源项目/版本/搜索领域（下载侧，S1 边界外不详述）。
- `Pages/PageDownload/ModDownloadLib.vb`（124KB）：**名字误导**——实际是游戏本体/加载器安装库（`McDownloadClient`/OptiFine/Forge/NeoForge/Fabric/LiteLoader 安装链 + `McInstallRequest`/`McInstall`），**不是**工坊 mod 下载。mod/资源下载在 `Pages/PageDownload/Resource/`（`PageResource` 基类 + `PageDownloadMod` 等薄派生页）。
- `PageResource.xaml.vb`（266 行）：社区资源搜索页基类；`TargetInstance`/`TargetName`（:70-74）静态预置字段在 `Loaded` 时应用为筛选器（版本/加载器自动匹配，:82-108）——与 2.3 下载入口构成完整的「对象上下文跨页传递」。

---

## 三、游戏库与 IA 实现机制（导航层级/分区构成/路径步数/对象作用域分区）

### 3.1 导航层级（自顶向下）

```
顶部全局导航（FormMain.xaml:120-131，5 个 MyRadioButton 常驻）
  启动(0) 下载(1) 联机(2) 设置(3) 更多(4)
     │
     ├─ 顶级页（PageType 0-6）：左栏 PageXxxLeft（MyPageLeft + MyListItem RadioBox）+ 右栏 PageXxxRight（MyPageRight）
     │     每个功能区左栏=分区导航（PageSubType 枚举值 = PanItem.Children 下标）
     │     · 下载：PageDownloadLeft（6 子页：安装/Mod/整合包/数据包/资源包/光影）
     │     · 设置：PageSetupLeft（4 子页：启动/联机/UI/系统）
     │     · 更多：PageOtherLeft（3 子页：帮助/关于/测试）
     │
     └─ 次页面（PageType 7-9，PageStack 栈 + PanTitleInner 返回标题栏）
           · InstanceSetup(7)「版本设置 - {实例名}」← 对象作用域分区页
           · ResourceDetail(8)「{资源名}」← 带参数 Additional={Project,...}
           · HelpDetail(9)「{帮助条目名}」
```

- 顶部→左栏的分发：`PageChange`（`FormMain.xaml.vb:1342-1370`）先按 `PageNameGet(Stack) == ""` 判定顶级/次级：顶级→同步顶部 `PanTitleSelect.Children(Stack)` 勾选 + 对应左栏 `PanItem.Children(SubType)` 勾选 → `PageChangeActual`；次级→仅左栏勾选（实例子页时）。
- 次页面进入/退出动画：`PageChangeActual`（:1421-1435）— `PanTitleMain` 150ms 淡出+X+12 → `PanTitleInner` 200ms 后淡入+350ms OutBack X 归零；`PageChangeExit`（:1544-1561）反向 + `PageStack.Clear()`。
- 返回：`PageBack`（:1381-1387）— `PageStack.Any()` → `PageChangeActual(PageStack(0))`，否则回 Launch。
- 页面栈语义：主→子 `PageStack.Insert(0, PageCurrent)`（:1419/1434）；同层子→子 更新栈顶（:1412-1420，含「返回更上层时弹出到目标」）；`PageStackData`（:1300-1334）`Additional` 携带跳页参数，`PageType` 与 `Integer` 双向隐式转换。

### 3.2 「实例」作为导航对象的分区载体（PageInstanceLeft）

**核心机制：「实例」（McInstance）不进全局导航，而是以 `PageInstanceLeft.Instance`（Shared 全局引用，`PageInstanceLeft.xaml.vb:7`）为作用域锚点，挂一组分区页（PageSubType.Instance*）：**

- 分区构成（`PageInstanceLeft.xaml`，5 个 MyListItem RadioBox）：
  | 项 | Tag→PageSubType | 页面类 | 附带按钮 |
  |---|---|---|---|
  | 概览 | 0 → InstanceOverall | PageInstanceOverall | — |
  | 设置 | 1 → InstanceSetup | PageInstanceSetup | 「初始化」重置按钮（Reset，:111-117 弹确认） |
  | Mod 管理 | 2 → InstanceMod | PageInstanceMod | 「刷新」按钮（清三重缓存） |
  | Mod 管理（不可装 mod 时替代项） | 3 → InstanceModDisabled | PageInstanceModDisabled | — |
  | 导出 | 4 → InstanceExport | PageInstanceExport | 「刷新」按钮 |
  - `RefreshModDisabled`（:9-17，Loaded 时按 `Instance.Modable` 二选一显示 ItemMod/ItemModDisabled）——**对象能力决定分区可见性**。
- 全部分区页通过 `PageInstanceLeft.Instance` 读取对象数据（如 `PageInstanceMod.LoaderRun` 用 `Instance.PathIndie & "mods\"`、`PageInstanceOverall.Reload` 用 `Instance.PathVersion`）——**实例不是页面参数，而是全局选中态**；切实例=重赋值 `PageInstanceLeft.Instance` + `PageChange(InstanceSetup, 0)`。
- 分区切换：`PageCheck`（:29-33，各 Item.Check 事件，`Tag`→`PageChange`）；`PageChange`（:61-72，`AniControlEnabled` 包裹）；`PageGet`（:35-56）懒加载单例（`FrmInstanceOverall/FrmInstanceMod/FrmInstanceModDisabled/FrmInstanceSetup/FrmInstanceExport` 模块级静态）；`PageChangeRun`（:73-90，130ms+30ms 两段式）。
- 分区级刷新：`Refresh(SubType)`（:100-109）分发到子页 + 重新勾选对应 Item；`PageInstanceLeft.Refresh()`（IRefreshable）= 刷当前子页。
- 选中态回写：`PageNameRefresh` → `LabTitleInner.Text = "版本设置 - " & Instance.Name`（`FormMain.xaml.vb:1242`），返回栏始终显示当前对象名。

### 3.3 「选游戏」到内容区的完整路径（PageSelect = 版本选择页）

- `PageSelectLeft`（405 行 .vb）：左栏=MC 文件夹列表（`MyListItem` RadioBox，:75）+ 类型化右键菜单（三种文件夹类型 Vanilla/RenamedVanilla/Custom 各不同菜单项组合，:36-66）+ 底部固定操作（新建/添加已有/导入整合包，:91-112）+ 齿轮按钮打开菜单（:77-82）；`McFolderListLoader.PreviewFinish` → `McFolderListUI()` 重建列表，内容相同则跳过（:16-25）。
- `PageSelectRight`（240 行 .vb）：右栏=实例卡片列表（`McInstanceListLoader` 扫 `versions\`）；`McInstanceListContent`（:116-160）为每项懒绑按钮组：收藏（星标切换 + 列表刷新）、删除（`DeleteInstance`，回收站/就地 UI 移除/卡片计数-1）、**设置按钮或右键** → `PageInstanceLeft.Instance = Instance` + `FrmMain.PageChange(PageType.InstanceSetup, 0)`（:144-150）。
- `Item_Click`（:167-177）：单击实例 = `McInstanceSelected = Instance` + `FrmMain.PageBack()`（**选中并返回启动页，不进分区页**）；错误实例=打开文件夹。
- 空态：`PageSelectRight.xaml.vb` 的 `McInstanceListUI`（:95-110）四分支（无实例/搜索无结果/隐藏模式/正常），空态卡片内嵌下载引导按钮（`BtnEmptyDownload` → `PageChange(Download, DownloadInstall)`，:179-181）。

**路径步数（PCL2 实测语义）**：
- 选中即用：启动页 → 版本选择页（1 步）→ 单击实例（2 步）→ PageBack 回启动页。共 2 步，**对象=启动参数，不进分区**。
- 进入对象分区：启动页 → 版本选择页（1 步）→ 设置按钮/右键（2 步）→ 版本设置·概览（PageStack 压栈，标题栏显示「版本设置 - 名」）→ 分区 tabs（3 步，同层 PageChangeRun 130ms+30ms，无入栈）。返回 = 标题栏返回按钮 1 步弹栈回上一层。
- 跨区跳转（mod 管理区 → 下载区）：`PageInstanceMod.BtnManageDownload` → `PageChange(Download, DownloadMod)`（全局页切换，110ms+30ms，带 TargetInstance 参数预置）；详情 → `PageChange(ResourceDetail, Additional=...)`（次页面带对象参数）。

### 3.4 MyPageRight 状态机（`Controls/MyPageRight.vb`，513 行）

- 状态枚举（:18-29）：`Empty → LoaderWait → LoaderEnter → LoaderStayForce → LoaderStay → LoaderExit → ContentEnter → ContentStay`，加 `ContentExit`（子页面刷新退出）/`PageExit`（切页退出）。
- 双驱动：`PageLoaderInit`（:62-152，LoaderTask/LoaderCombo 双泛型重载）接 `LoaderBase.State`（`OnStateChangedUi`，:85/134）；`PreviewFinish` 回调在 `PageExit/ContentExit` 期间**自旋等待**（:78-83：`Do While PageState = PageExit OrElse ContentExit : Thread.Sleep(10)`，避免退出动画被 UI 初始化重置）+ 后置 `Thread.Sleep(20)`（大量初始化控件导致掉帧）。
- `LoaderWait` 400ms 防闪烁门（:184/290：`AaCode(AddressOf PageOnLoaderStayFinished, 400)`）——加载器已完成也别急着闪加载环。
- `TriggerEnterAnimation`（:392-428）：逐项 `Opacity 0→1` 100ms + `TranslateY -16→+5→+16`（250ms Fluent + 350ms OutBack 双轨），`Delay += 25`；滚动条 `TranslateX 10→0` 350ms；末尾 `AaCode(PageOnEnterAnimationFinished, after:=True)`。
- `TriggerExitAnimation`（:431-462）：逐项 `-1` opacity 70ms + `Y -6`，`Delay += 15`，逐项 `IsHitTestVisible = False`，`after` 链统一 `Collapsed`。
- 动画控件白名单（:478）：`MyCard`/`MyHint`/`MyExtraTextButton`/`TextBlock`/`MyTextButton`；`DisabledPageAnimControls`（:467）逐控件禁用后门。
- `PageOnContentExit`（:254-276）：子页面改内容先退出再进（供 3.2 的分区切换驱动）。

### 3.5 MyPageLeft 动画（`Controls/MyPageLeft.vb`，108 行）

- 无 `AnimatedControl`：整页缩放（0.96→1，400ms OutBack(2) + 100ms 淡入；退出 110ms 缩到 0.95 + 80ms/30ms 淡出）。
- 有 `AnimatedControl`：逐项进入 — 初始 `Opacity=0`+`TranslateX=-25` → 100ms 淡入(Weak) + `X+5` 200ms Fluent + `X+20` 300ms OutBack(Weak)，`Delay += Math.Max(15 - Id, 7) * 2`（逐项加速）；`MyListItem.IsMouseOverAnimationEnabled = False`（:42），`Delay+280` 后恢复并 `RefreshColor`（:47-51）；`MyVirtualizingElement.TryInit` 强制实例化（:33）。退出逐项 50ms 淡出 + `X-6`，delay = `70/Count*Id` 均分。
- `#2436` 还原（:34-38）：Collapsed 项的退出动画残留（Opacity/TranslateTransform）在进入前显式还原。
- `AnimatedControl`/`PanScroll` 均为**字符串名属性 + FindName**（:6-15，#6664：Loaded 前拿不到控件，不能用 Binding）。

### 3.6 全局常驻区（对应 M4）

- 顶部 5 tab（启动/下载/联机/设置/更多，`FormMain.xaml:120-131`）。
- 右下角 `MyExtraButton` 竖排（`FormMain.xaml:169-179`）：返回顶部（`BtnExtraBack`）、任务管理（`BtnExtraDownload`，下载任务计数/进度环/Ribble）、投降（愚人节彩蛋）、关闭 Minecraft、音乐。
- 任务管理=全局 `PageType.TaskManager`（PageSpeed 页），任何页可 `PageChange(TaskManager)`（`FormMain.xaml.vb:1061/1638`）。

---

## 四、可迁移建议（映射 SWDM 2.1：球体主页 SphereHomePage → GameId 参数化游戏主页 → 分区 tabs/横条）

> 原则：不照抄实现，迁机制不迁代码；参数一律待重标定；SWDM 2.1 是 C# WPF/.NET 8（与 PCL2 同栈，机制可直接映射）。

1. **对象作用域分区页 = 「PageSubType 枚举 + 左栏单选导航 + 懒加载单例」三件套**。PCL2 的实例分区（概览/设置/Mod/导出）全部通过 `PageSubType`（数值=左栏 StackPanel 下标）+ 左栏 `MyListItem` RadioBox + `PageGet` 懒单例实现，分区切换 130ms+30ms(after) 两段式。SWDM 映射：游戏主页内分区 tabs（mod 工坊/新闻/价格）用同一模式——枚举 GameTabType + 主页内 TabItem/RadioBox 切换 + 分区视图懒单例（首次访问才 new）；切分区只换 ContentPresenter.Child 不重建页面（保留滚动位置与状态，PCL2 靠页面单例天然获得）。
2. **全局导航只放常驻区，对象分区绝不上全局导航**。PCL2 顶部只有 5 个常驻 tab；实例分区挂在「次页面」栈里（PageStack + 返回标题栏）。SWDM 映射：球体主页=选择入口（L0）；选中游戏=进入 GameId 参数化的游戏主页（次层，标题栏/面包屑带返回）；下载/库/设置=全局常驻（贴顶部或侧边）。**对象分区（mod 工坊/新闻/价格）严格限制在游戏主页内，不进全局导航**——这正是 M3 的源码级佐证。
3. **对象上下文传递：参数化优于 PCL2 的全局 Static**。PCL2 用 `PageInstanceLeft.Instance`（Shared 全局可变）+ 次页面 `Additional` 参数两种方式；前者简单但可测试性差（全局状态泄漏）。SWDM 建议：GameId 作为导航参数注入（`Navigate(GamePage, gameId)`），主页/分区全部从参数取对象；仅在确需跨页联动的下载任务等少数场景用全局会话（core 会话原语，见 DEV_PLAN 跨域依赖）。
4. **跨区跳转带参数预置（D5 核心机制）**：PCL2「下载新 Mod」= 预置 `PageResource.TargetInstance/TargetName` 后跳全局下载页，落地页 Loaded 时自动套用筛选器（版本/加载器）。SWDM 映射：新闻分区「相关 mod」→ 预置 `ModListPage.TargetGameId/appid` 跳工坊分区；patchnotes 触发 mod 更新检查入口同样走参数预置（跳的是 mod 库分区 + 触发更新检查，而非直接弹更新）。
5. **mod 库扫描 = 文件夹时间戳增量 + 两段加载器 + 6h 缓存**：`LoaderFolderRun`（目录最后写入时间 MaxDepth 递归比较，未变不跑）→ 本地扫描 → 联网信息（缓存 TTL 6h，键=内容 hash+版本+加载器）。SWDM 映射：本地 mod 列表（已下载的工坊文件）扫描同样可用目录时间戳增量；联网部分对工坊没有 CurseForge/Modrinth 双源，但**指纹匹配机制可迁**——SWDM 已有 steamcmd manifest/文件 id 映射，更新判定用 `PublishedFileDetails` 的 `time_updated` 或文件 hash 比对（具体策略待 steam-net 域定，参数类待重标定）。
6. **更新提醒分级呈现**：PCL2 顶栏计数标签（「可更新 (N)」，0 时隐藏）+ 项内更新按钮（悬浮 devoted 图标 + 当前/最新版本对比文案 + 相对时间）+ 批量更新底栏。不做主动推送。SWDM 新闻-mod 联动的最小版（D5）可复用这个形态：新闻分区「有 mod 更新」计数标签 + mod 库项内更新入口；三档通知强度映射 D11。
7. **多选交互全套**：点击=勾选、Ctrl+A 全选、滑动多选（SwipeStart/SwipeEnd 区间批量设 Checked）、底部悬浮操作栏（bottomBarShownCount 状态机只播一次出现动画 + 列表底部预留 95px）。这一套 SWDM mod 库批量管理可直接照搬交互（实现用 WPF 原生事件即可，PCL2 的实现就是 MouseEnter/Leave/Up + 共享区间状态）。
8. **懒加载三档按内容重量选**：视口档（LazyLoadBehavior 等价=ItemContainerGenerator 或自己挂 ScrollViewer ViewportChanged）、交互档（首次悬停才构建右键菜单/按钮组）、内容档（进视口才填图片/联网字段）。SWDM mod 列表项图片多，重点用视口档+内容档；按钮组少时交互档可省。
9. **页面状态机 + 加载器双驱动**（MyPageRight × LoaderBase）：加载中/失败/完成各有页面视觉态，`LoaderWait` 400ms 防闪烁门，`PreviewFinish` 退出动画期间自旋。SWDM 的 AsyncCache 已有状态层，补上 UI 侧状态机即可（gui 域 wave2 相关）。
10. **切页防雪崩闸门**（`AniControlEnabled` 计数器）：批量重建/切页期间全局冻结控件动画。SWDM 若自绘动画继续用 Storyboard，可用等价的 `AnimationGuard`(int) 静态计数器 + using 块。
11. **SharedSizeScope 链**：FormMain 容器层声明一次 `Grid.IsSharedSizeScope=True`，页面内列用 `SharedSizeGroup` 跨项对齐（版本列/时间列/来源列）。SWDM mod 列表若要表格级对齐，迁移此模式（比 ListView AutoColumn 简单且可控）。
12. **手工列表的可控性收益**：PCL2 全仓零 ItemsControl 换来逐项交互完全控制（悬停背景缩放 0.996、按钮组延迟渐现、勾选条回弹、滑动多选）。SWDM 2.0 列表已有自绘基础，2.1 mod 库维持手工列表路线（不引 DataGrid/ListBox 虚拟化）；但**性能兜底必须有**：不可见跳过动画 + 懒创建视觉元素（PCL2 的经验是这两条足够撑百级列表，未实测千级——标待复验）。

---

## 五、对 research.md D/M 矩阵的更正建议

> 条目号 + 更正内容 + 源码证据。仅评 S2 域范围内的条目（D5、M1-M5）。

### D5（新闻-mod 联动：同 appid 串分区 + patchnotes 触发 mod 更新提醒）

**结论：保留，但实现路径建议改为「参数预置跳转 + 计数标签」而非「直接触发更新检查」。**

源码证据（PCL2 的同构机制）：
1. **对象上下文跨区传递 = 参数预置字段 + 落地页 Loaded 套用**：`PageInstanceMod.BtnManageDownload`（`PageInstanceMod.xaml.vb:336-341`）设 `PageResource.TargetInstance`/`TargetName` 后 `PageChange(Download, DownloadMod)`；`PageResource.PageResource_Loaded`（`PageResource.xaml.vb:82-108`）读取并自动设版本/加载器筛选器，`TargetInstance = Nothing` 即消费即清。SWDM 的 appid 串分区应照此：新闻项点击「相关 mod」→ 预置 `TargetGameId` → 跳工坊分区。**不要用全局 Static 长驻对象**（PCL2 的 `PageInstanceLeft.Instance` 是反面教材：全局可变、测试性差）。
2. **更新提醒呈现=计数标签 + 项内入口，非弹窗**：`PageInstanceMod.RefreshBars`（`PageInstanceMod.xaml.vb:174-180`）顶栏「可更新 (N)」计数标签（N=0 且非当前过滤时隐藏）；`MyLocalModItem.Refresh`（:331-336）项内 `BtnUpdate` + 对比文案（`GetUpdateCompareDescription`，:297-315）+ 右键看更新日志（:458-475）+ 点击弹三选确认（:478-486）。映射 patchnotes 触发 mod 更新提醒：新闻分区里标「该游戏有 N 个 mod 可更新」计数标签 + 点击跳 mod 库分区（`Filter=CanUpdate` 等价的筛选器自动套用，参 `LocalResourceLoaders.vb:342-343` 的 `#4677` 同步逻辑——联网结果回来时若用户正停留在「可更新」过滤页则同步刷新列表）。参数 6h TTL（`LocalResourceLoaders.vb:117`）移植到 SWDM **待重标定**（先问能否更短：工坊更新频率低，或可 1-2h）。
3. **批量更新 = LoaderCombo 下载 + 防重入清单 + 风险警告记忆**：`PageInstanceMod.UpdateMods`（:538-659）——`UpdatingInstanceModFolders` 列表防重入（:650，扫描器自旋等待，:10-22）；≥15 个或首次弹警告并 `Settings.Set` 记忆（:540-546）；`LoaderTaskbarAdd` + 全局下载按钮 `ShowRefresh`/`Ribble`（:652-654）。映射：patchnotes 触发的「检查并更新」走下载内核既有任务体系，提醒强度按 D11 三档映射。
4. **补充更正**：research.md D5 写「patchnotes 标签新闻触发 mod 更新检查入口」——PCL2 无此功能（无新闻页，见 S1 边界），此为 SWDM 原创。可迁的是 PCL2 的**更新检查机制**（指纹匹配 + 缓存 TTL + 双判定门控），而非「新闻触发」本身。建议 D5 备注从「PCL2 F1+IA 支柱① 可行性依据」改为「机制部分=PCL2 更新检查体系源码级验证，联动部分=SWDM 原创（无直接源码对标）」，避免可行性依据被误读。

### M1（球体=L0 选中即进游戏主页）

**结论：保留；补充 PCL2 对照语义（选中 vs 进入的分离设计值得照抄）。**

源码证据：`PageSelectRight.Item_Click`（`:167-177`）单击实例=`McInstanceSelected=Instance` + `PageBack()`（选中即返回启动页，不进分区）；进入分区=设置按钮/右键（`:144-150`）。即 **PCL2 的「选择」与「进入对象分区」是两个独立动作**。映射：球体单击=选中+聚焦贴面（预览态）→ 再点/双击才进游戏主页；或单击直接进主页（更激进）。SWDM 已判「选中即进游戏主页」——源码佐证两种皆可行，PCL2 的分离设计好处是"选完回去启动"路径短。此项最终归属 gui 域 R 矩阵判定，S2 仅提供源码参照。

### M2（游戏主页承载分区，GameId 参数化）

**结论：保留；关键更正=PCL2 用全局 Shared 实例引用而非参数化，SWDM 应做得更好。**

源码证据：`PageInstanceLeft.Instance`（`PageInstanceLeft.xaml.vb:7`，`Public Shared Instance As McInstance`）全局可变；所有分区页直接读它（`PageInstanceMod.xaml.vb:62`、`PageInstanceOverall.xaml.vb:27/32` 等）；切实例靠外部先赋值再 `PageChange(InstanceSetup, 0)`（`PageSelectRight.xaml.vb:144-145`）。次页面带参数的只有 ResourceDetail/HelpDetail（`FormMain.xaml.vb:1243-1246` `PageStackData.Additional`）。**更正建议**：research.md M2 应补充实现纪律——「GameId 必须作为导航参数（页内不可变），禁止 PCL2 式全局 Shared CurrentGame；确需全局会话的场景用 core 会话原语（DEV_PLAN 跨域依赖已列）」。理由：PCL2 全局实例引用导致页面状态与对象切换的时序耦合（切实例必须先赋值再切页，且分区页共享同一引用，无法并行存在两个对象的视图），对 SWDM 的可测试性是硬伤（回归测试要 mock 全局静态）。

### M3（分区=主页内 tabs 不上全局导航）

**结论：保留且升级为「源码级强证据」。**

源码证据：PCL2 全局导航仅 5 个常驻 tab（`FormMain.xaml:120-131`）；实例分区（概览/设置/Mod/导出，`PageInstanceLeft.xaml:6-33`）全部在次页面 InstanceSetup 内的左栏导航，`PageSubType.Instance*`（`FormMain.xaml.vb:1226-1230`）为对象作用域枚举，不与全局 PageType 混；分区切换=同层 `PageChangeRun`（130ms+30ms，`PageInstanceLeft.xaml.vb:73-90`）不压 PageStack。下载区分区（Download* 6 个）虽在顶级页但同样限于左栏 `PageDownloadLeft`。**没有任何分区页出现在顶部全局导航**——这正是 M3 的完整源码佐证。SWDM 游戏主页内的 mod 工坊/新闻/价格 tabs 照此：同层切换、不进全局导航栈、切分区保留主页滚动状态（靠分区视图单例）。

### M4（全局区=下载/库/设置常驻）

**结论：保留；补充 PCL2 的全局悬浮按钮常驻区（SWDM 可选择性迁）。**

源码证据：顶部 5 tab 常驻（`FormMain.xaml:120-131`）；右下角 MyExtraButton 常驻组（`FormMain.xaml:169-179`）含任务管理（`BtnExtraDownload.ShowRefresh()`/`Ribble()`，下载完成时波浪提示，`PageInstanceMod.xaml.vb:653-654`）与返回顶部；任务管理=全局 `PageType.TaskManager` 任何页可 `PageChange`（`FormMain.xaml.vb:1061`）。research.md M4「勿扩」的判断与源码一致（PCL2 全局区就这 5+悬浮组，未膨胀）。SWDM 2.1 全局区=下载/库/设置（M4 已列），如加任务管理悬浮入口可参照 PCL2 的 `ShowRefresh` 计数 + `Ribble` 完成反馈；不加亦不违背 M4。

### M5（封面悬停预览页=已判「去」）

**结论：维持「去」；S2 域补充一条源码侧支持。**

源码证据：PCL2 的选择页预览=实例列表项本身（Logo + 标题 + 描述，`MyLocalModItem.xaml` 等价结构），**无悬停整页预览**；详细信息通过点击进入对象分区页（PageInstanceOverall）承载（`PageInstanceOverall.Reload` 把实例 Logo/名称/描述渲染为头部项，`PageInstanceOverall.xaml.vb:19-34`）。即「预览=列表项内信息浓缩 + 详情进分区页」的两段式，无中间预览层。这支持 M5「去」的判定：球体聚焦贴面（M1）已覆盖预览语义，再设悬停预览页=PCL2 也没有的冗余层。

---

## 附：S2 复核未覆盖 / 待复验清单

- PCL2 无新闻页（S1 边界），D5 的「新闻侧」机制无源码对标，仅 mod 更新侧（本文二/五）有源码级证据。
- 数值类参数全部待重标定：切页 110/130+30ms、逐项进入 delay+=25（右）/`Max(15-Id,7)*2`（左）、LoaderWait 400ms、勾选 200/300ms、悬停 120/180ms、底栏 60/120/150/90/270ms、搜索 MaxBlurCount=6/MinBlurSimilarity=0.35、缓存 TTL 6h、ProgressWeight=1.5/mod、滑块等。
- 二手文档中本克隆不存在的文件（PageLogRight/PageInstanceCompResource/MyCompItem/PageHomepage/PageTools 等）所载结论，本次未验证（属社区版增量），标注为「未在本克隆验证」，不采信也不否定。
- PageDownloadInstall/PageDownloadCompDetail/PageSetup* 等仅粗读结构，未逐行精读（超出 S2 边界或已由机制级证据覆盖）。
- ModAnimation 增量引擎的帧循环细节（S1/二手已覆盖且属模块层，本次仅复核了调用层 API 与闸门，与二手一致）。
