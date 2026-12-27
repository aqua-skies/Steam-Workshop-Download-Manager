# PCL2 源码实现原理研究（汇编版）· 对标 SWDM 2.1

> 生成：2026-10-09 00:55 · 作者：research-lead（汇编自 S1/S2 part 文件）
> 任务来源：captain 转发用户指令——研究 PCL2 源码中与 SWDM 2.1 对应功能的实现原理（新闻/资讯生态、mod 库管理、更新检查、游戏库与 IA；价格模块 PCL2 无，跳过）
> 源码基：`C:\Users\Lenovo\Desktop\程序设计\PCL2_ref`（captain 克隆，**全程只读，未做任何修改**）；VB.NET + WPF，主代码目录 `Plain Craft Launcher 2\`
> 方法：subagent S1/S2 对本地克隆做源码级精读（read/grep/findstr，无网络依赖）；二手结论逐条对照复核（digest_B F5-F7 / pcl2_pages.md / pcl2_modules_controls.md），不符处保留差异记录
> part 文件（证据全文）：`docs/research2/notes/digest_2026-10-08_PCL2_source_S1.md`（资讯生态+更新检查，218 行）· `digest_2026-10-08_PCL2_source_S2.md`（mod 库+IA，299 行）
> 纪律：参数类结论一律标"待重标定"；二手与源码差异保留记录不删；开源脚手架级结论明确标注"非运行实现"

---

## 0. 摘要（六个核心结论）

1. **新闻/资讯生态=PCL2 主页远程 XAML 机制**（PageLaunchRight）：版本端点探测→跳过/下载→双键缓存→内容哈希门刷 UI→安全预扫（类型/成员黑名单）后 Markup.XamlReader.Load。可直接对标 SWDM 新闻模块的"版本轮询+缓存+哈希刷新"链（D3/D10/D12）。
2. **PCL2 启动器自更新的实质实现不可研究**：本地克隆为开源分支（VersionBranchMain="OpenSpace"），更新与联网通知整体桩化（ModSecret.vb 空方法+FormMain:431-433 声明"避免滥用隐患"）。SWDM 更新路线对照 Velopack，PCL2 仅供接口设计参考。
3. **游戏版本更新提醒链路完整**（DlClientListMojangLoader→latest 字段 vs Registry Last 键→三按钮弹窗，更新日志按钮 >3h 才出现）= D3/D11 的完整对照样本。
4. **mod 库管理=两段加载器+指纹匹配**：目录时间戳增量扫描（未变不跑）→ 本地扫描 → 联网 6h TTL 缓存 + Modrinth/CurseForge 双源并行指纹匹配（MurmurHash2/SHA1）+ 更新判定门控（防降级）。
5. **IA 机制对 M2/M3 矩阵是关键输入**：实例分区=PageSubType 枚举（对象作用域）挂次页面 InstanceSetup（PageStack 栈+返回标题栏），**零分区页出现在全局导航**；但**全部分区页读全局 Shared 实例引用而非页面参数**（PCL2 的可测试性硬伤，SWDM 应 GameId 参数化）。
6. **M7 判"去"获源码佐证**：PCL2 自己把 WebBrowser 列入远程 XAML 黑名单；远程 XAML 执行=黑名单式防护非真沙箱。SWDM 远程内容应走数据驱动（JSON/RSS→DataTemplate）。

---

## 1. 功能一：新闻/资讯生态（S1 交付，文件/类/方法级）

### 1.1 类与方法地图

| 位置 | 类/方法 | 职责 |
|---|---|---|
| `Pages/PageLaunch/PageLaunchRight.xaml.vb` | `PageLaunchRight`（IRefreshable, IDispatcherUnhandledException） | 远程主页容器与全生命周期 |
| 同上 :20-31 | `Refresh()`+`RefreshLock` | 刷新入口（Loaded 触发，SyncLock 串行化） |
| 同上 :32-139 | `RefreshReal()` | 来源分发（本地文件/自填 URL/预设 20 档） |
| 同上 :143-186 | `OnlineLoader As LoaderTask(Of (Address,ShouldRefresh), Integer)`+"下载主页" | 联网拉取：版本探测→跳过/下载→写缓存→哈希变化才刷 |
| 同上 :192-213 | `ForceRefresh()`/`ClearCache()` | 强制刷新（清缓存三件套）+滚顶 |
| 同上 :219-250 | `LoadContent()`（UI 线程+锁） | XAML 预处理+实例化（哈希门） |
| 同上 :254-271 | `OnLoadContentFailed`/`DispatcherUnhandledException` | 解析失败两路兜底（弹窗仅本地/调试） |
| `Modules/Base/ModBase.vb:1106-1138` | `GetObjectFromXML(Str)` | 安全预扫（8 类型+3 成员黑名单）+ Markup.XamlReader.Load |
| `Modules/Base/ModLoader.vb:263-369` | `LoaderTask`/`ShouldStart`/`ReloadTimeout` | 加载器框架（输入比较+结果复用超时+线程中断） |
| `Modules/Base/ModNet.vb:10-88` | `NetRequestByClient`/`...Retry` | HTTP 层（三档超时 10s/30s/4s、重试 sleep 500ms、429 sleep 10s、403/404 不重试） |
| `Controls/Behaviors/Interfaces.vb:6-7` | `Interface IRefreshable` | 单方法统一刷新协议 |
| `Modules/ModEvent.vb:147-334` | `CustomEventService`/EventType 枚举 | 声明式事件协议（远程 XAML 按钮驱动） |
| `Resources/Custom.xaml`（345 行） | 内嵌教学模板 | Custom XAML 能力清单+默认主页落盘 |
| `FormMain.xaml.vb:1035-1052` | 拖入 .xaml 安装主页 | 复制到 PCL\Custom.xaml+UiCustomType=1+ForceRefresh |

### 1.2 数据流（远程主页）

```
触发：Loaded / ForceRefresh / 拖入 xaml
 ├─ RefreshReal() 读 UiCustomType（1=本地/2=自填/3=预设 0-19）
 │   预设 URL 表（:44-117）= 18 个 URL（预设 2-19：1 作者源 mcnews.meloong.com + 17 社区源）
 ├─ 有 Url 时：
 │   缓存命中（Url==CacheSavedPageUrl 且文件存在）→ 立即显缓存 → OnlineLoader.Start((Url,False)) 后台静默更新
 │   缓存不可用 → Hint"正在加载" + 清空 + OnlineLoader.Start((Url,True)) 全新下载（完成后刷）
 ├─ OnlineLoader（ReloadTimeout=10min 结果复用）：
 │   版本探测（.xaml→.xaml.ini；否则 +"/version"）→ ≤1000 字符校验 → 与 CacheSavedPageVersion 相等则 Return（跳过下载）
 │   版本探测异常不阻断（Warn 后继续拉全文）→ 拉全文 → 写双键缓存+文件 →
 │   LoadedContentHash≠GetStableHashCode(全文) 且 ShouldRefresh → Refresh()
 └─ LoadContent（UI 线程）：哈希门（相同内容不重绘）→ 剥除全部 xmlns → 注入固定命名空间
     → GetObjectFromXML 黑名单预扫 → XamlReader.Load → 加入容器；>3000ms 慢加载 Toast
     失败：本地/调试=弹窗重试/取消；联网=Toast（不打断）
```

### 1.3 远程 XAML 能力边界（安全面，M7 关键）

黑名单 8 类型：WebBrowser、Frame、MediaElement、ObjectDataProvider、XamlReader、Window、XmlDataProvider、SettingService；成员黑名单：Code、FactoryMethod、Static；剥除 xmlns 后仅注入 4 个固定命名空间（presentation/sys/x/local:PCL/core:MeloongCore）；高危事件（下载文件等）需 EventSafetyConfirm 用户确认门。**黑名单≠真沙箱**（local:PCL / core:MeloongCore 全控件可被远程实例化）。

---

## 2. 功能二：更新检查（S1 交付）

### 2.1 首要事实：开源分支桩化

`Modules/ModSecret.vb` 更新区（:145-165）全部空方法/桩：UpdateCheckByButton 仅 Hint"该版本中不包含更新功能"；UpdateRestart/UpdateReplace 空体（签名即设计意图：下载新 exe→进程替换→重启）；DownloadLatestPCL 供整合包打包。ServerLoader（"PCL 配置更新"，ReloadTimeout=1h）壳在 Body 桩化。FormMain:431-433 开源声明（VersionBranchMain="OpenSpace"）："更新与联网通知：避免滥用隐患"不包含在开源版。

**结论**：PCL2 启动器自更新的实质实现（服务端、版本协议、下载替换）不在公开源码，只能从脚手架与消费侧推断。SWDM 更新路线对照 `wpf_stack.md` 的 Velopack 选型，PCL2 仅供接口设计参考。

### 2.2 公开源码可见组件

- `ComboSystemUpdate` 四档设置（自动下载/提示/仅重大漏洞/关闭；选关闭弹警告可回退）+ ComboSystemActivity 三档公告（PageSetupSystem.xaml:124-136）
- `IsLauncherNewest()`：读 PathTemp\Cache\Notice.cfg（"｜"分隔，索引 1=快照/2=正式版版本号），字段值<=VersionCode(408/410) 即最新（PageSetupSystem.xaml.vb:109-120）
- 消费侧门：PclLogger 反馈门（非最新版隐藏反馈按钮+"更新至最新版或许可解决"）/ PageOtherLeft 反馈禁止 / ModCrash 崩溃建议
- 启动时序：EULA 后 ServerLoader.Start()（BelowNormal）+ 清理自动更新残留 exe（FormMain:411-427）

### 2.3 游戏版本更新提醒（完整实现，D3/D11 对照样本）

数据源 DlClientListMojangLoader（version_manifest.json，LoaderTask 未设 ReloadTimeout=不复用结果）+ BMCLAPI 镜像。提醒逻辑（ModDownload.vb:252-267）：latest.snapshot/release 与注册表 ToolUpdateReleaseLast/SnapshotLast（默认关）不同且未提示过→弹窗。弹窗（ModMinecraft.vb:2385-2416）：[确定][下载][更新日志]，**更新日志按钮仅发布>3h 才出现**（防打扰人因设计）；[下载] 跳下载安装页并预选版本。

---

## 3. 功能三：mod 库管理（S2 交付，文件/类/方法级）

### 3.1 领域模型 LocalResourceFile（Modules/Resource/LocalResourceFile.vb）

IsEnabled=扩展名判定（.jar/.zip/.litemod；.disabled/.old=禁用）；EnabledName=规范化去重键；CurseForgeHash=MurmurHash2（种子 1，跳过空白字节）+ ModrinthHash=SHA1，均带 ModHash.ini 缓存（键=`{启用名}-{LastWriteTime}-{长度}-C/M` 哈希）；HasUpdate=两级设置门控（隐藏功能开关+版本级禁止更新）；Project/ProjectVersion setter 触发 OnUpdate→UI 项就地刷新。

### 3.2 两段加载器 LocalResourceLoaders（.vb, 349 行）

- **LocalResourceLoader**（本地扫描，LoaderTask）：UpdatingInstanceModFolders 防竞争自旋→EnumerateFiles 递归+扩展名白名单→同名启/禁用去重→排序→启动联网加载器
- **LocalResourceOnlineLoader**（联网检查）：LocalMod.json 缓存（版本号校验+**6h TTL**，键=ModrinthHash+VanillaName+ModLoaders）；Modrinth/CurseForge **双线程并行**（sha1 version_files POST→projects 批量→update_individual；MurmurHash2 fingerprints/432 POST→mods 批量→latestFilesIndexes 过滤→mods/files 批量）；更新判定=ReleaseDate+loader 集合 SequenceEqual（防降级，不向下扩展 MC 小版本）；双源同文件合并下载源+changelog；任一源失败整批 OnlineDataLoaded=false 下次重查；结果按当前过滤器同步刷列表（#4677）或仅刷计数
- **LoaderFolderRun**（ModLoader.vb:741-789）：目录最后写入时间 MaxDepth 递归比较，未变不跑（RunOnUpdated/ForceRun/UpdateOnly 三档）

### 3.3 页面 PageInstanceMod（.vb 839 行）

PageLoaderInit 绑定+手动 LoaderRun；ModItems ConcurrentDictionary 缓存（键=EnabledName）；顶栏 4 过滤标签带计数（0 时隐藏）；底栏 bottomBarShownCount 状态机（仅 0→N 播一次出现动画，三段 Y 关键帧）；批量启禁=重命名+.disabled/.old+四处就地替换；更新=LoaderCombo（ProgressWeight=1.5/mod）+防重入清单+≥15 个风险警告记忆+任务栏 Ribble；删除=回收站+五处就地移除；滑动多选共享区间状态+Ctrl+A 全选；搜索多字段加权（MaxBlurCount=6/MinBlurSimilarity=0.35）。

**跨区下载入口（D5 关键机制）**：BtnManageDownload（:336-341）预置 PageResource.TargetInstance/TargetName 后跳全局下载页，落地页 Loaded 自动套版本/加载器筛选（消费即清）。

注：`Pages/PageDownload/ModDownloadLib.vb`（124KB）名字误导——实为游戏本体/加载器安装库，非工坊 mod 下载。

---

## 4. 功能四：游戏库与 IA（S2 交付）

### 4.1 导航层级

```
顶部全局导航（FormMain.xaml:120-131，5 常驻 MyRadioButton）：启动(0)/下载(1)/联机(2)/设置(3)/更多(4)
  ├─ 顶级页（PageType 0-6）：左栏 PageXxxLeft（MyPageLeft+MyListItem RadioBox 分区导航，PageSubType=左栏下标）+右栏 PageXxxRight
  │     下载 6 子页 / 设置 4 子页 / 更多 3 子页
  └─ 次页面（PageType 7-9，PageStack 栈+PanTitleInner 返回标题栏）
        InstanceSetup(7)"版本设置 - {实例名}"=对象作用域分区页；ResourceDetail(8)带 Additional 参数；HelpDetail(9)
```

### 4.2 实例作为导航对象的分区载体（PageInstanceLeft）

5 分区 RadioBox：概览(0)/设置(1)/Mod 管理(2)/ModDisabled(3，按 Instance.Modable 二选一显示=对象能力决定分区可见性）/导出（4)。PageGet 懒加载单例；PageChangeRun 130ms+30ms 两段式（同层不压栈）；分区级 Refresh(SubType) 分发。**全部分区页读 `PageInstanceLeft.Instance`（Shared 全局引用，:7）而非页面参数**——切对象=先赋值再 PageChange(InstanceSetup,0)。

### 4.3 路径步数（PCL2 实测语义）

- 选中即用：启动页→选择页（1）→单击实例（2）→PageBack 回启动（对象=启动参数，不进分区）
- 进入分区：选择页（1）→设置按钮/右键（2）→概览（PageStack 压栈）→分区 tabs（3，同层切换不入栈）；返回=标题栏 1 步弹栈
- 跨区跳转：mod 管理→下载区带参数预置（TargetInstance）；详情→ResourceDetail 带 Additional 对象参数

### 4.4 页面基础设施

- MyPageRight 状态机（513 行）：Empty→LoaderWait→LoaderEnter→LoaderStayForce→LoaderStay→LoaderExit→ContentEnter→ContentStay（+ContentExit/PageExit）；LoaderWait 400ms 防闪烁门；PreviewFinish 退出动画期间自旋；逐项进入 100ms 淡入+250/350ms 双轨 Y，delay+=25；动画控件白名单+逐控件禁用后门
- MyPageLeft（108 行）：AnimatedControl/PanScroll=字符串名属性+FindName（#6664：Loaded 前拿不到控件，不能用 Binding）；逐项进入动画+逐项加速 delay；MyVirtualizingElement.TryInit 强制实例化
- 全局常驻区：顶部 5 tab + 右下 MyExtraButton 组（返回顶部/任务管理 BtnExtraDownload.ShowRefresh+Ribble/关闭 MC/音乐）；任务管理=全局 PageType.TaskManager

---

## 5. 可迁移建议（合并去重，映射 SWDM 2.1 C# WPF/.NET 8；不照抄但效果一致）

| # | 建议 | PCL2 源码依据 | SWDM 落点 |
|---|---|---|---|
| P-T1 | 版本轮询协议：轻量版本端点→相等跳过全文→内容哈希变化才刷 UI；两道哈希门 | PageLaunchRight:166-182,223-225 | 新闻列表用 ETag/Last-Modified（HTTP 条件请求=PCL2 未用的超越项）+版本端点；哈希 System.IO.Hashing.XxHash64；TTL 兜底必须有 |
| P-T2 | 双键缓存+先显后更：命中立即显缓存→后台静默更新；清空页面仅缓存不可用路径 | PageLaunchRight:121-135 | 新闻列表持久化+启动先显缓存；P8 TTL 兜底=源不换版本号时缓存永不过期风险的实证 |
| P-T3 | 统一刷新协议：单方法 IRefreshable；页面不支持刷新给可见反馈非死按键 | Interfaces.vb:6-7；ModEvent.vb:246-252 | C# `interface IRefreshable { void Refresh(); }`+RelayCommand（贴按键有效性纪律） |
| P-T4 | 失败降级分层：网络失败=Toast 保留旧缓存；解析失败才用户可见；仅本地内容给重试弹窗 | PageLaunchRight:184,254-262 | 新闻请求失败静默回退缓存（D10） |
| P-T5 | 通知强度四档+关闭需警告确认；"更新日志/详情"按钮延迟出现（>3h）防打扰 | PageSetupSystem.xaml:124-130+.vb:92-101；ModMinecraft:2401 | D11 升四档 |
| P-T6 | 对象分区三件套：枚举（GameTabType）+单选导航+懒加载单例；切分区只换 ContentPresenter.Child（保留滚动/状态） | PageSubType+PageGet+PageChangeRun | 游戏主页内 mod 工坊/新闻/价格 tabs |
| P-T7 | 全局导航只放常驻区，对象分区绝不上全局导航 | FormMain.xaml:120-131 顶部 5 tab | M3 源码级佐证 |
| P-T8 | 对象上下文用导航参数，禁止全局 Shared CurrentGame | PageInstanceLeft.Instance（反面教材） | GameId 参数化（可测试性+解时序耦合） |
| P-T9 | 跨区跳转带参数预置：预置字段+落地页 Loaded 套筛选器（消费即清） | PageInstanceMod:336-341+PageResource:82-108 | D5 新闻→工坊联动 |
| P-T10 | mod 库扫描：目录时间戳增量+两段加载器+缓存 TTL；更新判定用 time_updated/hash 比对（指纹机制可迁，双源无工坊对应） | LoaderFolderRun+LocalResourceOnlineLoader | 本地工坊文件扫描（参数 6h 待重标定） |
| P-T11 | 更新提醒分级呈现：顶栏计数标签（"可更新 (N)"，0 时隐藏）+项内更新入口+批量更新底栏；不做主动推送 | PageInstanceMod:174-180+MyLocalModItem:331-336 | D5 最小版形态 |
| P-T12 | 懒加载三档按内容重量选：视口档/交互档（首次悬停绑菜单）/内容档（进视口填字段图片） | LazyLoadBehavior/ContentHandler/MyLocalModItem.Refresh | SWDM mod 列表重点视口档+内容档 |
| P-T13 | 慢加载用户提示+版本字符串防御（1000 字符上限+JSON 完整性检查） | PageLaunchRight:164,244；ModNet:23-30 | 新闻页慢渲染提示+版本端点限长 |
| P-T14 | 切页动画闸门（AniControlEnabled 计数器等价=AnimationGuard(int)+using）+手工列表维持（不引虚拟化）+不可见跳过动画作性能兜底（千级列表未实测，待复验） | ModAnimation/PCL2 全仓零 ItemsControl | gui 域动画与列表路线 |
| P-T15 | 开源/发布分层教训：敏感模块桩化+常量双分支编译 | ModSecret.vb+FormMain:431-433 | SWDM 若做开源/发布拆分同此分层；敏感端点走配置注入 |
| P-T16 | 远程内容生态走数据驱动（JSON/RSS→DataTemplate），动态 UI 仅限白名单控件集；不执行远程 XAML | GetObjectFromXML 黑名单≠沙箱；WebBrowser 被作者自己拉黑 | M7 的 SWDM 正面路线 |

---

## 6. 与 research.md D/M 矩阵的更正项（汇编 S1+S2 建议）

| 条目 | 更正 | 源码证据 |
|---|---|---|
| **D3** | 留，补三细节：①版本端点失败不阻断主流程（Warn 后拉全文）；②内容哈希实为两道门（下载完成门联动 ShouldRefresh+实例化门）；③PCL2 无 ETag/304，SWDM 用 HTTP 条件请求是超越项非照抄 | PageLaunchRight:171-174,182,223-225 |
| **D5** | 留，改实现路径+依据表述：路径=参数预置跳转（TargetInstance 机制）+计数标签呈现+项内更新入口，非"直接触发更新检查"；**依据须更正**——联动部分=SWDM 原创（PCL2 无新闻页），可迁的只是 mod 更新检查体系（指纹匹配+6h TTL+双判定门控），避免可行性依据被误读 | PageInstanceMod:336-341；PageResource:82-108；LocalResourceLoaders:117 |
| **D7** | 留，诚实标注：PCL2 主页刷新**无用户可见设置项**（10min=LoaderTask 结果复用工程常量，用户面只有手动刷新/重进页面）；"默认保守值+单设置项"是 SWDM **新增设计**（优于 PCL2），不应继续挂靠"PCL2 F7"为既有功能依据 | PageLaunchRight:143；ModLoader:287-289 |
| **D10** | 留，证据升级：先显缓存再后台静默更新=显式设计；清空页面仅缓存不可用路径；TTL 兜底必要性实证=版本号相等即 Return，源长期不换版本号则缓存永不过期（P8 风险形态确认） | PageLaunchRight:121-135,166-169 |
| **D11** | 建议升四档+关闭需二次确认警告（人因防误关）；"更新日志"按钮 >3h 延迟出现可映射"有新更新"提示档位 | PageSetupSystem.xaml:124-130+.vb:92-101；ModMinecraft:2401 |
| **D12** | 留，补一条：不支持刷新的页面须可见反馈（红字"当前页面不支持刷新操作！"）——刷新协议必须含"不支持时的可见反馈"，直接对应用户按键有效性纪律 | ModEvent.vb:246-252；Interfaces.vb:6-7 |
| **M1** | 留：PCL2"选择"与"进入分区"是两个独立动作（单击=选中+PageBack；按钮/右键才进分区），源码佐证两种交互皆可行；SWDM 已判"选中即进游戏主页"，分离设计的好处是"选完回去启动"路径短（最终归 gui 域 R 矩阵判定） | PageSelectRight:167-177 |
| **M2** | 留+关键纪律更正：GameId **必须导航参数化**（页内不可变），**禁止 PCL2 式全局 Shared CurrentGame**——可测试性硬伤（回归测试要 mock 全局静态）+切对象时序耦合（先赋值再切页）；确需全局会话的场景用 core 会话原语 | PageInstanceLeft.xaml.vb:7（反面教材） |
| **M3** | 升级为源码级强证据：PCL2 全局导航仅 5 常驻 tab；实例分区 PageSubType.Instance*（对象作用域枚举）仅挂在次页面 InstanceSetup 内的左栏；分区切换同层 130ms+30ms 不压 PageStack；**零分区页出现在全局导航** | FormMain.xaml:120-131；FormMain.xaml.vb:1226-1230；PageInstanceLeft:73-90 |
| **M4** | 留+补充：PCL2 全局悬浮按钮常驻组（任务管理 ShowRefresh 计数+Ribble 完成反馈+返回顶部）可选择性迁；"勿扩"判断与源码一致 | FormMain.xaml:169-179 |
| **M5** | 维持"去"：PCL2 同为"列表项内信息浓缩+详情进分区页"两段式，无悬停整页预览层 | PageInstanceOverall:19-34 |
| **M7** | 维持"去"，证据强化为三条源码实证：①PCL2 **自己把 WebBrowser 列入远程 XAML 黑名单**；②远程 XAML 执行=黑名单式防护非真沙箱（local:PCL/core:MeloongCore 全控件可被远程实例化）；③高危事件需用户确认门。SWDM 远程内容生态走数据驱动（JSON/RSS→DataTemplate） | ModBase.vb:1116-1138；PageLaunchRight:235-240；ModEvent:416-427 |

> 更正项应用方式：本表为 research.md §2.3/§2.4 D/M 矩阵的修订依据；research.md 已新增 §2.7「PCL2 源码复核更正」集中落档（见该节）。

---

## 7. 二手结论复核汇总（设计对照纪律）

| 二手结论 | 判定 | 差异记录（保留） |
|---|---|---|
| F5 无独立资讯页 | **符合** | Pages/ 8 个页面域枚举实证，无 News 命名 |
| F6 主页机制=远程 Custom.xaml 生态 | **部分符合** | ①计数偏差：二手"~16 社区源" vs 源码 18 个 URL 预设（17 社区+1 作者源，PageLaunchRight:44-117）；②漏 Resources/Custom.xaml 内嵌教学模板+拖入 .xaml 安装入口（FormMain:1035-1052）；③漏安全黑名单设计 |
| F7 主页更新机制 | **部分符合** | ①失败弹窗（重试/取消）仅在调试或本地文件模式，常规联网主页失败只是 Toast（二手高估重试交互面）；②漏"缓存命中先显缓存再后台静默更新"（D10 原型）；③漏 /version 无后缀分支、ShouldRefresh 条件、Measure/Arrange 异常兜底、慢加载 3s 提示；④漏网络层参数（10s/30s/4s+500ms+429-10s） |
| 双栏页面架构（pcl2_pages） | **符合** | 实现细节差异：AnimatedControl/PanScroll 是字符串名+FindName（#6664 注释明说不能用 Binding），二手写成 C# Binding ElementName（社区版写法误当通用事实） |
| 切页两段式时序 | **符合（数值精确）** | 主页 110ms+30ms(after)；子页 130ms+30ms(after)；AniStop 交叉停止+AniControlEnabled 闸门 |
| 手工列表+SharedSizeGroup | **符合（更强）** | 全仓 grep ItemsControl/VirtualizingPanel 零命中；差异：SharedSizeGroup 控件本克隆为 MyResourceItem（二手引 MyCompItem=社区版名）；二手称日志页 RichTextBox 虚拟化例外=本克隆无 PageLogRight，标"未在本克隆验证"不删 |
| 懒加载 | **符合** | 实为三档叠加：视口档（LazyLoadBehavior/MyVirtualizingElement）+交互档（ContentHandler/InitLate 首次悬停绑菜单）+内容档（MyLocalModItem 进视口才 Refresh） |

---

## 8. 参数待重标定清单（合并，移植前一律实测，先问"能否更短/更小"）

主页 ReloadTimeout 10min；版本字符串上限 1000 字符；慢加载阈值 3000ms；NetRequestByClientRetry 超时梯度 10s/30s/4s、重试 sleep 500ms、429 sleep 10s、二阶段门 5.5s；ServerLoader ReloadTimeout 1h（配置/公告节流≠新版本检测间隔）；MyImage 图片缓存 7 天；游戏更新提示">3h 更新日志"、">1d 绝对时间"；Notice.cfg 字段数<3 判 Nothing；切页 110/130+30ms；逐项进入 delay+=25（右）/Max(15-Id,7)*2（左）；LoaderWait 400ms；勾选 200/300ms；悬停 120/180ms；底栏 60/120/150/90/270ms；搜索 MaxBlurCount=6/MinBlurSimilarity=0.35；mod 联网缓存 TTL 6h；ProgressWeight=1.5/mod；多选滑动区间参数。

---

## 9. 未覆盖/待复验

- PCL2 启动器自更新实质实现不在公开源码（开源分支桩化）——凡涉及更新检查的结论均"开源脚手架级，非运行实现"
- 二手文档中本克隆不存在的文件（PageLogRight/PageInstanceCompResource/MyCompItem/PageTools 等）所载结论=社区版增量，标"未在本克隆验证"，不采信也不否定
- digest_B F6 计数差异（二手 ~16 vs 源码 18）可能因 main 分支快照与本地克隆版本不同，口径以本地源码为准
- 手工列表性能兜底未实测千级列表（PCL2 经验撑百级），标待复验
- 本任务与 17 项白天复验无冲突（纯本地源码读取）

---

## 10. 索引

- part S1：`docs/research2/notes/digest_2026-10-08_PCL2_source_S1.md`（218 行）
- part S2：`docs/research2/notes/digest_2026-10-08_PCL2_source_S2.md`（299 行）
- SWDM 2.1 矩阵落点：`swdm2/docs/process/takeover_2.1/research.md` §2.7「PCL2 源码复核更正」
- 二手结论基线：`docs/research2/notes/digest_2026-10-08_B_content_benchmarks.md`（F5-F7）、`docs/research2/pcl2_pages.md`、`pcl2_modules_controls.md`
