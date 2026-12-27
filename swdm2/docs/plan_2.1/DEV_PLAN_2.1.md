# DEV_PLAN_2.1.md · SWDM 2.1 开发计划 v1.1（captain 已认可 · 2.1 开发启动）

> 状态：**2.1 开发计划 v1.1 定稿（captain 2026-10-09 10:1x 认可=最后一道规划门通过；用户三裁决已入：LLM 渠道=在线 API、R7-R9 验收口径=PCL2 式过场、关机时机=仅版本发布后）。2.1 开发已启动。**
> 落盘：`swdm2\docs\plan_2.1\DEV_PLAN_2.1.md`（本轮新建目录，只写不 commit）
> 数据时点：2026-10-09 01:56 · 本轮属性：零产品代码、零 commit、只读采信（E 子域起草+docs-lead 核验修正两处：补 §1 ④体验打磨支柱段、修正 §2 R15 判定标签为「未实现」以对齐 v0.7 终判 6/9/1 分布）
> 读取版本声明：docs.md 302行 · core.md 243行定稿 · sysfeat.md v0.2 253行 · steam-net.md 309行 · dl-kernel.md 235行(含§11) · **gui.md=终判 v0.7 264行** · gui_pcl2_ref.md 236行 · dlk_pcl2_ref.md 109行 · qa.md 144行 · research.md 238行。未读：takeover_2.1/raw/**、gui_inv_a/b/d2/w2b、gui_research_c.md（授权批前不读）、swdm2/src|tests。
> 来源与诚实标注声明：全任务行引用域报告 §+任务 ID；gui.md 一律锚「§N+R#」（该文件 v0.3→v0.7 漂移过，本次读到的=v0.7）；二手采信链=域报告→raw→代码，未经 docs 域独立复核；PCL2 参数类一律标「参数须实测重标定」；文件中找不到的条目写「未核实」。R1-R16 判定一律引 v0.7 原值不改判。

---

## §1 大方向（四支柱 + 待定需求区）

1. **① 游戏为中心 IA 重构**：启动=选一款游戏（球体主页=入口，贴面聚焦=预览态、确认=进入）；mod 工坊/新闻/价格=该游戏下级分区（GameId 参数化页挂游戏主页 L1 内 tabs，不上全局导航）；不做多游戏横向比较；下载/库/设置=全局常驻。主路径=选游戏 1 步→游戏主页 1 步→分区 0 步=最短 2 步达工坊。四架构契约（返回栈区域语义/分区缓存失效/在途请求取消/NoSecondCurrentGame）入架构契约级（gui §6.1；research §2.7 M2 关键纪律更正：GameId 必须导航参数化，禁止 PCL2 式全局 Shared CurrentGame）。同构基线=Prism per-instance 对象作用域分区+Steam 库选定即达（research §2.4 M1-M4，B 级）。
2. **② 价格模块**：双渠道——isthereanydeal.com 公用 API（**新路径** OpenAPI 2.11.0：`/games/overview/v2`(gids≤200, 需key) 为主端点，`/lookup/id/shop/{shopId}/v1`(匿名) 为 AppId→uuid 桥，Steam shopId=61；旧 v01/v02 端点 2026 已全部 404 关停，任何引用旧路径的二手资料作废——steam-net §2.4.1 实摸）+ 本地大模型自由搜索（OpenAI 兼容形态）。取现价/史低/价格变化；字段来源诚实标注 ITAD/LLM+时效+置信；LLM 幻觉恒 Unverified、永不出 Verified、±50% 离群丢弃（steam-net §2.4.2）。ToS 四约束写进设计契约（research §2.6 合规事项）。类型基础=core C2/C3；展示=gui 三级诚实阶梯；接入=steam-net SN-9。
3. **③ 新闻模块**：ISteamNews/GetNewsForApp v2 匿名主通道（实测 200，gid 稳定主键）+ store RSS 降级（零账号零 key，research+steam-net 双证）；UI 抄 PCL2 瀑布流（ItemsControl+WaterfallPanel+五段卡片），界面 70-80% 可照抄 WorkshopBrowsePage（gui §6.2）；刷新协议=内容哈希变化才刷 UI（起评 15-30min，PCL2 10min 不可照抄）；限流护栏覆盖新闻拉取（news bucket+三阶段白天实测，steam-net §5.2）。
4. **④ 体验打磨**：R1-R16 差距逐条补齐（gui 任务组 G-R01~G-R16，判定=已实现 6/部分 9/未实现 1，v0.7 终判）+ 已验证参数复用（IME 输入法处理、操作钮必须在窗口可见区内几何断言、WCAG 实算令牌纪律）+ 死钮治理（Navigate/GoBack/Initialize 三处 InvalidateRequerySuggested；未绑定=禁用≠死钮）+ 体感参数桌面级重标定（即时反馈三档阈值 150ms 等，**参数须实测重标定**，联动 research 参数表 26 项分发与 gui 动画时长族）。
5. **待定需求区**：2.1 大方向已两次扩容且用户需求仍在演进；新增需求先入此区经讨论组三原则评估再立项，不直接进任务表。

---

## §2 需求对照区（R1-R16 · 判定一律=gui.md v0.7 终判）

源指针均为 gui.md §4 R#（v0.7 · 收口承接者 2026-10-09）。判分分布：**已实现 6 / 部分 9 / 未实现 1 / 未验证 0**。

| R# | 要求要点 | v0.7 终判 | 映射（2.1 落点） | 源指针 |
|---|---|---|---|---|
| R1 | 新手旅程每步反馈无死钮（确认无响应=当年罪状） | **已实现**（瑕疵：首次未绑定引导路径无专门 e2e 串联；确认流不 Bind=sysfeat 实锤 IA 断点） | sysfeat S1.2 确认即 Bind+首绑引导 e2e | §4 R1 |
| R2 | 工坊条目必须有缩略图/图标 | **部分**（槽位在位+两路真源填充；三通道规格/缓存/Fallback 全无；ModListItem 零宿主=死亡组件；渲染截图证据缺） | gui G-R02（真实条目走一次+截图、ModListItem 接入或裁剪）+dl-kernel DL-4 小图直下+steam-net SN-16 | §4 R2+§4.0+§5.5 |
| R3 | 标题不加"mod"冗余前缀 | **已实现**（瑕疵=行内标题与状态文本无分隔） | gui G-R03 wave2b/c 列表层补 | §4 R3 |
| R4 | 默认排序=热度/名字 | **部分**（SortCombo 空壳阻断操作；默认口径双真源漂移 VM=UpdatedAt vs 服务端订阅最多） | steam-net SN-1/SN-2 双 defect+gui G-R04 | §4 R4+§4.0 |
| R5 | 工坊页内快捷切游戏 | **部分**（t67 顶栏快切在位；命令链非物理鼠标） | **与 IA 重构同源**+e2e 新链物理实测 | §4 R5 |
| R6 | 右上 -/* 钮适当放大 | **已实现**（28×28+ScaleTransform 1.1/150ms；无截图证据） | gui G-R06 wave2c 量化+日间物理 hover | §4 R6 |
| R7 | 切换动画：上到下渲染+半透明凝实+拉抽屉 | **部分**（110/30ms 过场在位；页面级抽屉未统一；参数待重标定） | gui G-R07+PCL2 M1/M8/M9/M12（**参数须实测重标定**） | §4 R7 |
| R8 | 进详情：左选项卡文字左移虚化→左拉消失 | **部分**（左侧选项卡条存在；Orchestrator 四相在位；相序运行时未验证） | gui G-R08+M2/M11 | §4 R8 |
| R9 | 切主页/下载/设置：右拉出+上到下拉右 | **部分**（通用过场在位；方向性无专门断言） | gui G-R09+M2/M12 | §4 R9 |
| R10 | 运动物理：快→减速→停→过冲回退 | **已实现**（Overshoot 件+OutBack stagger；easing 用 QuinticEase 非文档 BackEase=债#16） | gui G-R10+**M4 必做**（自研 OutBack 公式禁以 QuinticEase 充当） | §4 R10 |
| R11 | 配色活跃轻松轻盈 | **已实现**（25 令牌双模式+WCAG 实算；「8 级色阶」断言不成立=实 6 级） | 保持；新组件一律接令牌 | §4 R11 |
| R12 | 默认游戏卡：名/图标(名上方)/开始/下载mod+空态 | **已实现（规格偏差 6 处）**（图标三偏差待 v8/v9 绑定态截图=唯一关键缺口） | sysfeat S2 全组+gui §五 卡片契约 | §4 R12+§4.2-1 |
| R13 | 边缘圆弧连接 | **部分**（Radius 令牌 4/6/6/8 零消费；SwdmCard 硬编码 5；视觉引擎不可判按条款 4 保持） | gui G-R13 债#3 清零（改绑令牌+标量单源守护） | §4 R13+§4.2-2 |
| R14 | 球体细则（12+ 子项） | **部分**（机制齐全；两子项未做=透视远暗近亮深度衰减+底色换图标虚化后处理；相机取景被 ApplyCameraTransform 逐帧覆盖；取景口径已落定≈0.64W/0.58H） | gui G-R14（两子项+相机白天动态核对） | §4 R14+§4.2 |
| R15 | 切换钮在上部选项卡中部+球体后移虚化+左选项卡先左移虚化再左拉消失 | **未实现**（球体透视后移虚化=无任何实现/接线记录；其余子项部分；"上部选项卡中部"=设计分歧点需裁决） | **与 IA 重构同源**：接线球体退场相（SphereProfile 未接线=D-08/债#1/债#4） | §4 R15+§4.2-3 |
| R16 | 所有按钮（含次级页）全测试/反馈/截图 | **部分**（217×8 在位但为树转储文本口径；shots/ 零可用；下载行零行级按钮可见；D-10「Mod 详情（示例）」常驻生产导航待复核） | qa Q-R16 sweep 扩展+D-10 讨论组复核 | §4 R16+§4.1 |

差距清单索引：五列判定矩阵（现状/代码/截图/实测/缺口）由 gui 域 D2+wave2b/wave2c 已填并吸收（v0.7）；代码级证据池 gui_inv_a/b/w2b.md 仍未获读取授权（docs 域未读），如开发期需回溯 R6/R10/R11/R13/R14 代码级细节，须 captain 先开授权。

---

## §3 任务拆分（2.1 编号体系 · 逐条不省略 · 每条=源 §+任务 ID+验收/验证要点）

### 3.1 core 域（core.md 第二部分 · C1-C6 · 定稿，captain 已认可纳入）

| 编号 | 任务（源） | 验收判据/验证方式（引 core.md） |
|---|---|---|
| C1 | 新闻领域模型原语 NewsId/NewsItem/NewsSource/NewsError（§C1） | 4 类型 sealed record；NewsId string 承载拒空/空白；NewsItem ctor+init setter 双路径拷贝（新类型不带旧债 L5）；Enum.IsDefined 契约测试；CoreTestsDriver 全绿+[Fact]/[Theory]+InlineData（禁 MemberData/ClassData 静默 skip=假绿） |
| C2 | 价格域原语 Money/PriceSnapshot/PriceSource（§C2） | Money 禁 double/float、负数被拒、ISO4217；PriceSnapshot 单实例=单一来源快照（ToS③类型层强制）；PriceSource 枚举+`string? ModelName` 表达「LLM:\<model>」；IsAuthoritative 使"LLM 幻觉不得呈现为确定事实"类型层可辨；时间戳 Kind==Utc |
| C3 | CurrentGameContext 会话原语（§C3） | 不可变快照（AppId 强类型）；Core 只定义契约不持有可变状态不广播（广播归 sysfeat）；切换=新实例；守护测试：Core 无 mutable 静态当前游戏状态 |
| C4 | ImmutabilityTests 自动化通道（可选）（§C4） | 反射扫 sealed record 断言 init-only+集合只读；故意破坏副本时 fail、恢复后 pass；现有 7 手写 [Fact] 保持通过 |
| C5 | 已知债务修复批次（§C5，**六条独立小任务禁批量**） | C5-1 AppId 负数（`new AppId(-1)` 抛+72 测全绿）；C5-2 Dpapi JsonException 包装（坏 JSON 抛 CredentialStoreException+新 1 测）；C5-3 CollectionDetails 补测（4-5 [Fact]）；C5-4 DownloadTaskId 显式转换运算符；C5-5 IAsyncCache.cs:8 XML 注释转义（build -warnaserror 0-0）；C5-6 init setter 绕防御拷贝**先评估两路线**（record 原生 with vs 私有 setter+工厂）报 captain 认可后再修 |
| C6 | AsyncCache 默认 TTL+持久化层评估（可选）（§C6） | 构造加 `TimeSpan? defaultTtl` 向后兼容；持久化层先评估落点（core 原语 vs 上层组合）报 captain 不直接实现；TTL 数值属经验复验纪律交付前实测标定 |
| C5-6 附 | captain 认可记录（core.md 附） | 4 处红旗=2.1 债务批次归 core 域；C2"价格来源枚举进类型层强制"=用户诚实标注铁律落地；交接 4 条纠正转 docs 域记入校对清单 |

### 3.2 sysfeat 域（sysfeat.md §三 · S0-S7 · 定稿 v0.2）

| 编号 | 任务（源） | 验收判据/验证方式（引 sysfeat.md） | 跨域依赖 |
|---|---|---|---|
| S0.1 | 配置统一单写者 ConfigStore（captain 已定向方案 B=merge 语义，本轮只规划） | UpdateSection 节级 merge+原子写；交错序列 SelectGame↔Save ×3 重启后全节存活；写失败显式传播；守护测试 ≥4 例（DefaultGameTests 扩充）+真机重启 | 无（两写者均本域） |
| S0.2 | 装配断链族修复（四客户端：StoreSearchClient@MainShellVM:206/SteamWebApiClient@AppHost:112/CommunityPageSource@AppHost:113/CommunityCommentSource@AppHost:114） | 可达门恒 true 消失（Unreachable 时 IsCommunityReachable=false）；四客户端节流/熔断按契约生效；补零测试；纠正 AppHost:116-117 过时注释 | steam-net SN-13 契约收紧 |
| S0.3 | Serilog 管道挂载（CreateLogger 当前生产零调用） | 启动后日志按天滚动+脱敏；7 处吞诊断 catch 各有日志输出且用户文案不变 | core ILogger 注入方案（契约草稿 §六·3） |
| S1.1 | CurrentGameContext 会话上下文（演进自 DefaultGameService t64 通知底座） | 切换游戏所有订阅方（Browse/Sphere/Settings/分区 VM 族）按契约重建/刷新；持久化=重启恢复（交错序列存活=S0.1）；三处静默 catch 治理 | core C3 会话原语 |
| S1.2 | GameSelect 确认即 Bind（修 A 实锤断点：MainShell#110 只导航） | 顶栏快切→CurrentGameText 与全分区刷新；启动无默认游戏→引导路径可达 | gui 壳 |
| S1.3 | 分区 VM 族（GameId 参数化：Browse/News/Price） | 切游戏=分区清空重载+在途取消+返回栈分区语义（清分区栈保全局栈）；Browse 加载入口参数化 appId（现硬编码 550 MainShell#225） | gui 分区导航构造点=MainShellVM 新增分发 |
| S2.1 | R12 默认游戏卡两态状态机（有/无默认游戏）+守护测试 | 两态切换即时刷新；空态文案逐字"无默认游戏，前往设置"；两态各 ≥3 例 | gui §五 卡片契约 |
| S2.2 | "开始"钮=复用 t67 steam://run/{appid} | canExecute=已绑定；启动失败接 S0.3 日志（现#190-193 全静默） | — |
| S2.3 | "下载mod"通道=当前游戏→工坊浏览分区路由（与 S1.3 合并单一实现） | DownloadModCommand 携带 gameId 分区导航 | gui |
| S2.4 | 空态动作"前往设置"=NavigateSettings | 按钮真实有效（按键纪律） | — |
| S3.1 | NewsItem record+NewsPageViewModel | 加载/失败/空/内容四态；HasError 显式 RaisePropertyChanged（t68 横幅不现修复经验必抄）；"加载更多"真触发远端续页；双失败合计错误文案（照 ModDetail） | core C1 |
| S3.2 | NewsService（AppHost 线性注册，勿在 VM 自建） | 依赖=SteamHttpClientFactory+**IConnectivityState 必传**（吸取 CommunityCommentSource 断链教训）+节流桶+CurrentGameContext；appsettings 新增 News 节+PathService.NewsCacheDirectory；ISteamNews 主+store RSS 降级 | steam-net SN-7（INewsSource 契约照 IWorkshopBrowseSource） |
| S3.3 | 收藏/已读（gid 稳定主键+本地态+持久化独立节 News.Favorites） | 全局集合带来源游戏标签；持久化走 S0.1 单写者 | core/S0.1 |
| S3.4 | 更新提醒=复用 LibraryPageVM 更新检查链（角标+非阻塞 Hint） | 轮询 15-30min 起评先问"能否更长"再实测；仅"有更新"级提示（三档通知 D11） | — |
| S3.5 | 离线缓存回落（启动先显缓存再后台刷新+TTL 兜底） | IAsyncCache 引入（App 层当前零引用）；TTL 10min 起步白天实测命中率/新鲜度 | core C6 |
| S3.6 | 新闻→关联 mod 一键下载 | 入队契约四件套现成复用（EnqueueAsync+RegisterRow+navigateToDownloads+工厂委托照 MainShell#122-133）；patchnotes 标签新闻触发 mod 更新检查入口（D5 最小版） | dl-kernel（入队契约） |
| S4.1 | 价格 VM 族字段来源诚实标注（来源枚举+时效+置信三级） | 价格卡=原价划线+现价+折扣%+史低徽章 H/N/S（ITAD flag→转换器）；双渠道字段分立不覆盖（P6） | steam-net SN-9 DTO+gui 展示 |
| S4.2 | ITAD ToS 四约束落实 | ①可见标注/链接②ITAD 值原样③LLM 独立标注④不构成竞争 | steam-net+research+gui |
| S5 | Resume 活死钮接线（A 域执行） | OnResume#116-117 改调 scheduler.ResumeAsync(Id)；按钮点亮严格按 State==Paused；删过时注释 Row#108-110；Paused 点 Resume→状态真实翻转+行级 UI 即时更新+失败文本在 ProgressSnapshot.Message 可见 | dl-kernel DL-6（调度器补发总线事件=双侧） |
| S6 | CanExecuteChanged 传播修复（9df149e 声明落地） | ViewModelBase.RaisePropertyChanged 加 InvalidateRequerySuggested；删未用 using#2；分页/过滤/Reload 命令可用性即时刷新+守护测试 | qa R16 扫描增测（Browse 分页/过滤 UI 绑定刷新） |
| S7 | 工程清理（评估纳入，随相关任务捎带） | 死代码 3 处（MarshalToUi#193-201/WriteConfigured 死区#68-78/ConfigureSwdmOptions 评估保留）；过时注释 ×3；VM→View 耦合两项（需 gui 配合）；手工装配统一随 S3.2 | gui（耦合两项） |

### 3.3 steam-net 域（steam-net.md §6 · SN-1~SN-16 · 优先级：SN-3>SN-1/2>SN-7/8>SN-9>其余）

| 编号 | 任务（源 steam-net.md §6） | 验收判据 | 跨域依赖 |
|---|---|---|---|
| SN-1 | SortKey→URL 映射修复（CommunityWorkshopBrowseSource 消费 Query.SortKey/SortDescending→browsesort URL） | 各 SortKey 生成的 URL 含对应 browsesort；默认值与服务端一致；映射表单测+守护防回退 | 无 |
| SN-2 | 排序口径统一（消除本地默认 Title vs 服务端 totaluniquesubscribers 矛盾） | 本地默认=服务端默认，或显式声明客户端重排口径；Subscribers/UpdatedAt 恒 null 诚实标注 | sysfeat（客户端重排语义确认） |
| SN-3 | 四客户端韧性接线（throttler/breaker 注入） | 四客户端生产路径注入非 null；AppHost 注释与装配一致；**0 请求门断言**（可达门 null 恒通消除） | **sysfeat 修 AppHost 装配**（captain 已判；本域仅提供契约证据） |
| SN-4 | storesearch type=="app" 过滤+count 截断 | DTO Type 死字段被消费；客户端截断 count；StoreSearchClientTests 补断言 | 无 |
| SN-5 | 403 伪响应判别落码（无 Server:nginx/非预期体=代理中间层） | 判别器可测；403 分流 Blocked vs 伪 403 | 无 |
| SN-6 | 429 Retry-After 参数化解析 | 有 Retry-After 时按 min(ra,cap) 退避；无时走 RateLimited；含/不含双路径单测 | 与 SN-11 统一 |
| SN-7 | 新闻客户端模块（NewsClient：ISteamNews 主+store RSS 降级+缓存+per-game appid+诚实来源标注） | 零账号零 key；API 失败自动降级 RSS；字段来源标注齐；单测（桩）+白天 Online 实测；失败不报死路 | core C1/C6；sysfeat S3.2；gui 呈现 |
| SN-8 | 新闻韧性接入+重标定（news bucket+ResiliencePipeline+三阶段白天实测） | 间隔起点候选 50ms/breaker 独立实例阈值候选 3/冷却候选 30s（**全部待标定**，先问能否更短/更小）；判据=错误率<2% 最小档 | SN-7 画像先行 |
| SN-9 | 价格模块网络侧（PriceChannelRouter+ITAD 新路径客户端+LLM OpenAI 兼容渠道+PriceSnapshot DTO；落点建议 `Swdm2.Steam/Prices/`） | ITAD 主→LLM 兜底（403 不重试直接降级）；LLM 字段只叠加不覆盖且恒 Unverified；双失败合并错误消息；缓存分 TTL（现价 10min/史低 24h，**待复验**）；白天 key 下 overview/v2 实测 country=CN/US 对照 currency；ToS 四约束代码级守护；LLM ±50% 离群丢弃单测 | core（ItadGameId/Money+AsyncCache+ICredentialStore 存 key）；sysfeat（设置页两入口+注册引导链接 isthereanydeal.com/apps/my/）；gui；research（旧端点校对） |
| SN-10 | Throttler 参数族重标定（store/api/news+CB 5/60s+Runner stall 族+Probe 5s） | 全部参数有标定记录与来源（calibration_1 方法学白天批次） | 无 |
| SN-11 | 退避层裁决与实现（ResiliencePipeline 零重试 vs Backoff 死配置：接线 or 删） | 裁决落字；若接线与 dl-kernel 零重试域策略一致或显式分歧说明 | core（SteamOptions 死配置处置）；dl-kernel |
| SN-12 | Cdn 子域收尾（超时统一 Options+_resolvedServer 失效策略+EndpointProbe Cdn 探测位） | 超时常量无散乱硬编码；Cdn 可达性有状态位或显式排除 | 无 |
| SN-13 | 可选依赖收紧必填（CommunityPageSource 等契约议题） | 装配缺口在编译期不可再发生 | sysfeat 联合（装配处同步改） |
| SN-14 | shared.akamai 文档纠偏（HANDOVER A2/§6 修订） | 交接文档与代码一致（全仓零实现=弯路嫌疑坐实） | docs 域 |
| SN-15 | SteamCmdDeployer 自捕 IO 异常（契约漂移修复） | EnsureAsync 不再 raw 逃逸 UnauthorizedAccessException；ACL 拒绝路径单测 | 无 |
| SN-16 | 预览图接口契约落地（尺寸/变体建模 imw+空图占位约定） | WorkshopBrowseEntry 图字段含尺寸/变体；空图有显式占位约定 | gui/sysfeat 消费（R2 下游） |

### 3.4 dl-kernel 域（dl-kernel.md §8 · DL-1~DL-9 · P0=DL-1/DL-9）

| 编号 | 任务（源 dl-kernel.md §8） | 验收判据 | 跨域依赖 |
|---|---|---|---|
| DL-1 | 硬 kill 续传可靠性（ResumeStore↔OffsetFileWriter 64KB 缓冲漂移+无 final checksum，B 级推断高风险） | 硬 kill 后续传文件字节完整无零填充空洞；扩展 HttpSegmentKestrelTests 加进程级 kill 用例（现仅 ct 软取消）+final checksum 或段完成 flush 语义；84 测全绿+新增绿 | — |
| DL-2 | Router 重试+退避（IDM 差距 2/A9） | Network 类错误自动重试（可配置次数/退避）；重试状态+剩余次数经总线可见；重试耗尽才 Failed | core Backoff*（现零消费，接入需对齐默认值） |
| DL-3 | 限速/并发参数外部化+重标定（域内 9 const 全硬编码，DownloadOptions 域内零引用=双真源风险） | 9 const 收敛单一真源 DownloadOptions；Kestrel 基座 payload≥8MiB+参数化挡位+csv；判据 增益≥10%+错误率<2%；4/2 vs 8 对照+真 CDN 数据落 calibration 文档 | core DownloadOptions 字段清单（双真源裁决） |
| DL-4 | 小图轻量直下通道（新闻/价格配图走 HttpDirectProvider 单流，**不进 Router 回退链**） | <1MB 单流完成、失败 Result 显式；HttpDirectProvider 整文件零测试清零（新建含 GetDirectUrl 过渡 hack 修正后）；端到端落盘断言 | core 枚举+DownloadTask URL 字段；App 装配消费方确认；HttpClient 池隔离评估（research B P9） |
| DL-5 | 队列 AppId 上下文+PendingCount 修正（最小侵入=消费侧按 entry.Task.AppId 分组过滤） | IsTerminal/PendingCount 语义对 Failed 正确；分组过滤=视图动作不破 FIFO | — |
| DL-6 | Resume 接线域内配套（**关键域内缺口：DownloadScheduler 无 _bus，状态翻转不产总线事件**） | 转移点补发总线状态事件="点恢复→行立即变下载中"事件驱动（非轮询）；ResumeAsync 接受态口径=Paused 文档化+Preparing 分叉测试；RetryAsync 零覆盖清零 | sysfeat S5 联调真实鼠标测试（白天） |
| DL-7 | 错误语义精化（scheduler L130-134 丢异常文本+HttpDirectProvider ACL/IO 误标 Network） | 失败消息含 ex 类型+message；ACL 类错误不再误标 Network（不触发必然失败的 steamcmd 回退） | — |
| DL-8 | 文档一致性修复（6 处注释/值矛盾） | 注释与代码一致（review 或脚本可查） | — |
| DL-9 | 测试基建：temp 注入化（ACL 门根除） | 不设 TMP 环境变量时 84 测在沙箱全绿（或显式标注环境门）；SparseAllocatorTests/SpeedLimiterTests/HttpSegmentKestrelTests 改注入可写基目录 | — |

**dl-kernel 明确非目标（2.1）**：steamcmd 链限速/无损暂停（进程级架构限制）；图片进 Router 主/回退链；小图分段并发；图片缓存策略；队列优先级/插队。

### 3.5 gui 域（gui.md §4 R 矩阵补齐任务+§4.2 遗留 5 条+§6 计划）

**G-R01~G-R16（R 差距补齐任务组，源 gui.md §4 各行"2.1 补齐"列+§6.4；PCL2 参数输入=gui_pcl2_ref.md A3）：**

| 编号 | 任务 | 源 | 验收/验证要点 |
|---|---|---|---|
| G-R01 | 首绑引导 e2e 串联+确认流 Bind 修复验证+新链 button_sweep 扩展 | §4 R1 | 确认选择类按钮无响应=失败判据；物理输入全程 |
| G-R02 | 真实条目走一次+截图（wave2c）；三通道/缓存规格按三原则讨论组裁决（实现或裁剪）；ModListItem 零宿主处置=接入或删减（与 §6.2 新闻复用决策耦合） | §4 R2 | 缩略图渲染证据入 sweep_2.1/ |
| G-R03 | 列表层标题串直读补录（wave2b grep+wave2c）；若仍有前缀=数据层清理 | §4 R3 | 列表与详情双覆盖 |
| G-R04 | **最高优先之一**：SortCombo 补 3 个 ComboBoxItem（标题/订阅数/更新时间）或绑 ItemsSource+实测切换生效；默认口径裁决+SN-1/SN-2 双 defect 联动 | §4 R4 | 用户可切换排序键且生效 |
| G-R05 | 快切纳入新 e2e 分支+物理实测 | §4 R5 | 与 IA 同源 |
| G-R06 | wave2c 含标题栏则量化；日间物理 hover 复验 | §4 R6 | 截图+体感 |
| G-R07 | 按用户原文统一抽屉/过场语言+新栈实测标定（**参数须实测重标定**：110/30ms、350ms 标题层、位移量、25ms 交错、400ms 防闪烁门、TextBlock 0.6 透明度——gui_pcl2_ref §2.1 ⚠ 清单）；PCL2 无竖向下拉抽屉=先问"能否复用现有水平抽屉语言"再裁决（弯路嫌疑） | §4 R7 | 录屏/逐帧验证 |
| G-R08 | 详情进入全走 PageTransitionOrchestrator+相序按 R8 原文；逐帧验证文字位移与淡出同步性 | §4 R8 | 编排器 TextFade 相补位移维度（M11） |
| G-R09 | 按 R9 原文设计退场方向+逐帧验证 | §4 R9 | 同 R8 |
| G-R10 | 曲线量化（AnimationFrameSampler 采样数据公开）+自研 OutBack 公式实现（禁以 QuinticEase 充当——曲线性质不同）+一致性审查（grep 式代码评审对 M10 十五处清单）+日间体感复验 | §4 R10 | 采样比对（0/1/0.5/1 点+过冲峰值与时刻） |
| G-R11 | 保持；2.1 新组件一律接令牌 | §4 R11 | NoHardcodedColorTests 覆盖 .cs（补盲区，债#2） |
| G-R12 | 六偏差对照 §2.9 回归（图标位置/尺寸 48↔64/文案"开始"↔"开始游戏"/hover scale 触发器/链接钮/整卡可点）+Z-order 截图复核（v8/v9 轮 01_home_sphere_182753/183937 绑定态=唯一关键缺口，日间重读或用户实机抽查）+契约 id 后缀对齐 | §4 R12+§4.2-1 | 图标口径已结=真源 CDN header 图 |
| G-R13 | 清债：SwdmCard 等改绑 swdm-Radius 令牌+补"标量单源"守护测试（B 债#3）；圆角像素值视觉不可判≠否定，用代码审计闭环 | §4 R13+§4.2-2 | 令牌化+守护测试 |
| G-R14 | 两未做子项补齐（透视远暗近亮深度衰减渐变+底色换图标虚化后处理）；相机白天 SphereCapture 动态核对（ApplyCameraTransform 逐帧覆盖 t71 常量=债#1，构造器常量成死代码+SphereCameraFramingTests 复制常量=守护盲区 XD7）；贴边量化 | §4 R14 | 动态验证（未做过） |
| G-R15 | 接线球体退场相（SphereProfile 未接线=D-08/债#1）+按 R15 原文设计；位置布局分歧（"上部选项卡中部"）讨论组裁决 | §4 R15+§4.2-3 | 录屏/逐帧 |
| G-R16 | 新页 button_sweep 扩展含每钮截图；行级操作物理实测；D-10「Mod 详情（示例）」常驻生产导航讨论组复核（与 visual_system_2.0.md line 394"示例页降为次级"裁决冲突） | §4 R16 | 见 §4 验收判据 |

**gui §4.2 遗留缺口 5 条（全部并入本计划，处置路径见上表 G-R12/R13/R15/R02 及下条）：** ①R12 图标三偏差=唯一关键缺口 ②R13 圆角视觉不可判 ③R15 球体后移虚化=未实现 ④R2 浏览页缩略图渲染证据 ⑤R5/R7-R9 方向性=日间物理/逐帧（读图不可证无录屏；PCL2 参数输入已备=gui_pcl2_ref.md §2.1/A3 M1-M2、M11-M12）。

**gui §6 计划任务（2.1 编号 G-IA/G-新闻/G-价格/G-按键/G-舒适）：**

| 编号 | 任务 | 源 | 要点 |
|---|---|---|---|
| G-IA | IA 重构线框级方案（文字线框不画 XAML） | §6.1 | L0 球体选中即进（不加预览页，Steam 库+Playnite 双样本背书）/L1 游戏主页 GameId 参数化分区/全局区常驻；抉择 A=单 NavigationService+GameId 参数化页（复用 PageNavigationService+PageTransitionOrchestrator）>嵌套 Frame；抉择 B=ContentControl+分区按钮组>TabControl；抉择 C=两级有效返回+球体常驻快捷键；下载队列=全局（切换游戏不过滤丢失任务行，任务行带游戏名副标题）；结构同构=PCL2 Pages/PageDownload/Comp 式拆分=无需结构改造，新增 GameHubPage+分区组件；**验收【待成稿】**：入口 ≤2 次点击达任一分区+切换零幽灵上下文+每分区两级返回键真实有效；验证=XAML 静态断言+逻辑测试→日间 FlaUI→物理输入实测+NoSecondCurrentGame 守护断言；球体→游戏主页过场是否沿用 110/30ms=待重标定（经验复验纪律，联动 R7/R8/R9 口径） |
| G-新闻 | 新闻模块 UI | §6.2 | 列表卡=封面 16:9 懒加载+收藏星标（motion.spring 300ms 回弹）/标题 15/600 单行省略/摘要 12 两行/元数据行；详情=返回箭头+来源页名→title_lg→元信息→封面大图→正文（13px+行高 1.5-1.6，**参数待实测标定** C8）→底部固定操作栏（复用 ModDetail 粘性底栏 84ea955 模式）；首屏 20 条+日期分组+"加载更多"（不无限滚动，NN/g 有界流+VSP 可达性）；骨架=42px 行轮廓；空/错态=具体原因+重试；收藏=全局集合+来源游戏标签（库内可按游戏筛选）；接入点=MainShellVM 加 NavigateNewsCommand+导航条加 MainShell_Nav_NewsButton（成本≈1 命令+1 按钮+2 新页），IA 后下沉游戏分区 tabs；详情进入复用 SphereHomePage.OnGameTileClicked 接线范例（StartForward 四相→450ms→SwapDirect，失败降级 Navigate）；红线=新页转换器页面级注册（避债#8）+颜色一律 swdm-*（避债#6）+GoBackDeadButton 纪律+ButtonSweep 覆盖 |
| G-价格 | 价格模块 UI | §6.3 | 诚实标注三级阶梯（实证 ITAD=title_lg 18/600+划线原价+折扣胶囊+IsThereAnyDeal 徽章；中 LLM 结构化=次级卡+warning 描边+「AI 检索·待核验」徽章；低 LLM 自由文本=纯文本行"约 ¥29"+虚线+Tooltip，**禁止史低徽章/折扣胶囊**）；渠道分区呈现，低置信不与实证并排同字号混显；时效标注「更新于 X」vs「检索于 X」文案区分检索时间≠价格时间；>24h 整块灰化+刷新按钮真触发重取（与在途取消令牌联动）；措辞纪律（幻觉防御文案层：强制"约/参考价格/请以商店页面为准"，未命中=显式空态+原因+重试，禁静默 0/空白）；涨跌标记（降价 success.500↓+"降至史低"胶囊 ITAD flag=N；涨价 warning.500↑；**红涨绿跌文化直觉冲突须讨论组裁决 B9**）；ITAD 渠道设计契约四约束写入；SettingsPage 新增"币种/区服"偏好项；搁置=价格历史图表（若做=自绘 Path 优先，ScottPlot=弯路嫌疑）+降价提醒（2.2 议题）；去项=多区服比价表（P5 弯路）+抓 SteamDB 页面 |
| G-按键 | 按键有效性测试矩阵 | §6.5 | 原则=非必要不添加+每页每键真实有效+死按键禁止交付；新页面/新入口每键=真实用户端测试用例（日间物理输入），夜间逻辑层兜底；button_sweep 扩展覆盖新页（217×8→含新闻/价格/游戏壳）；反馈分级（轻量就地状态变化/下载完成 Hint 或系统通知/破坏性确认 Dialog z4/切换游戏=在途取消+状态机清理不弹 dialog） |
| G-舒适 | UI 舒适交互落地 | §6.6 | 已对齐零成本保持（动效谱系 90/150/200/250/300 落在国际区间 D1；空/错态具体化；PageBase+PageState 复用；图标+文字导航）；低成本新增=swdm-MotionMax(800ms)+">500ms 需理由"上限令牌+FocusVisualStyle 焦点环+骨架屏控件；复验项=阅读态字号 C8/涨跌配色 B9/白天换源复验 3 篇关键页+补检 2 主题；搁置=reduced-motion（WPF 无系统级查询，2.2）+游戏详情覆盖层 |
| G-建制 | 开发期 dev subagent 拆分建议 | §6.7 | A'=页面/导航/过场、B'=控件/主题/球体（与盘点子域一致保域知识复利）；构建/测试一律走 qa 串行窗口；wave 化派活+指令下单写全（subagent 不可中途追加）；专员失败无收尾=立即重派加固版（D→D2 先例） |

### 3.6 PCL2 参考并入表（gui_pcl2_ref.md A3 M1-M12 + dlk_pcl2_ref 可迁移清单 · 逐条 · **全部参数须实测重标定**）

| # | PCL2 机制（源 file:line） | 并入域/任务 | 超越原计划？ |
|---|---|---|---|
| M1 | 110ms swap→30ms 凝实页面切换双通道（FormMain.xaml.vb:1503-1539；SWDM 侧 Common.xaml:36-37=单一事实源） | gui G-R07+债#4 全链标定 | 否（对齐现状 110 口径） |
| M2 | MyPageLeft 列表逐项 -25→+20px OutBack 交错，`Max(15-Id,7)*2` 递减**无封顶**（MyPageLeft.vb:29-57） | gui G-R08/G-R09（SWDM 现状 stagger 25ms/400ms 封顶） | 部分（封顶是否解锁须讨论组先裁后增） |
| M3 | MyPageRight 加载状态机（LoaderWait 400ms 防闪烁门/Failed 态/PageOnForceExit 兜底，:173-249） | gui G-R01+sysfeat S3.1（PageBase 已同构） | 否 |
| M4 | AniEaseOutBack 公式 `1-(1-t)^p·cos(1.5πt)` + OutElastic（ModAnimation.vb:674-684/:732-742） | gui G-R10（替债#16 QuinticEase 近似） | **是（必做）** |
| M5 | AniEaseOutFluentWithInitial 初速度保留 `α=v0·T/D-1`（:638-654） | gui 平滑滚动/阴影/位移类 | **是（超越）** |
| M6 | 逐帧增量引擎 `property += Delta`+独立线程+RealOffset 标量（ModAnimation.vb:805-851、931-1064；MyScrollViewer.vb:22-35 指数 6） | gui SmoothScrollViewer 多次滚轮叠加不重置（A2 不变量④） | 部分（续算与线程模型复核） |
| M7 | MyListItem 行级悬停（背景气球 120ms+按钮组展开+padding `5+25×N`，MyListItem.xaml.vb:546-606） | gui G-R16/G-R01 反馈分级+**ModListItem 零宿主接入或裁剪** | **是（超越）** |
| M8 | 顶部 toast 抽屉（OutElastic 双段 400/200ms+收高 100ms，ModMain.vb:93-130） | gui G-R07"拉抽屉"+操作反馈轻量级 | **是（超越：SWDM 无 toast 组件须新建，讨论组裁决）** |
| M9 | 左栏宽度抽屉 180ms OutFluent(ExtraStrong)+阴影联动（FormMain.xaml.vb:1564-1592） | gui G-R07 抽屉统一（宽度伸缩 vs SWDM DrawerSlide 300ms 位移式——取向须裁决） | 部分 |
| M10 | OutBack 出现处清单 15 处 4 类（gui_pcl2_ref §2.4） | gui G-R10 一致性审查（审计输入） | 否 |
| M11 | 标题层文字先左移虚化（X+12 InFluent 150ms+fade，FormMain:1428-1429；X-18 退场 :1552） | gui G-R08 相序（编排器 TextFade 相补位移维度） | 部分 |
| M12 | 滚动条 X+10px 参与页面过场（MyPageRight.vb:422-423/448-451，350/90ms） | gui G-R07/G-R09 过场编排细节 | **是（超越：SWDM 现无滚动条过场参与）** |

**dlk_pcl2_ref 可迁移清单（逐条并入 dl-kernel 任务，源 dlk_pcl2_ref.md §5/§4；参数 24+ 项全标「须实测重标定」）：**

| PCL2 机制（源） | 并入任务 | 移植结论 |
|---|---|---|
| 断点线程复用（ModNet.vb:842-847）+链表合并（:1188-1203） | DL-1 | 部分可移植（蓝本）；SWDM 需自建暂停状态机+持久化续存+final checksum |
| **新任务清空 Download 缓存目录**（NetManager.Start :1805-1816） | DL-1（避开） | **反面教材必须避开**（跨次续传必丢；SWDM ResumeStore 雏形方向正确） |
| 整文件 SHA+size+ContentLength 预检+合并后校验（:941-947/:1205）+失败重试 ≤3 次 500ms 线性退避（:1233-1235）→删文件禁源重下（:1243） | DL-1 | **直接可移植**（final checksum 范本）；分段校验为 SWDM 新增 |
| 四层重试（API 梯度 3 轮 10s/30s/4s+500ms、429→10s，:44-88；源级熔断 :1079-1084；单退化 :1105-1120；任务级阈值 `min(10000,max(剩余×8,线程×8+3))` :1350） | DL-2 | **轮廓整体移植**；数值全实测（先问能否更短；500ms/10s 偏保守） |
| 自适应超时 `clamp(平均建连,15s)×(1+FailCount)`≤30s（:909）+慢速掐死（包间隔>5s 且<1K/s，:1025-1027） | DL-2/DL-3 | 自适应超时代替固定 30s 段超时 |
| 动态分裂（最大碎片尾部 60% 处 :855-862；最小碎片 256KB :772/861；全局 64 线程 Settings.vb:117【对 Steam CDN 过激+429 高危】；不分割阈值 1MB :674-682） | DL-3/DL-4 | 机制可移植数值全实测；1MB 印证 SWDM minSeg 既有方向；64 线程=不照抄清单第 4 条 |
| 30 点滑窗速度（200ms 采样、权重 30→1，:1683-1696）+`^0.9` 进度非线性（:739-743）+任务栏 EMA 0.9+0.1（ModLoader.vb:695-698）+双层节流 100/300ms | DL-3/G6 体感 | 纯数学可移植；瞬时/峰值字段双方都无=SWDM 新增；**伪造进度曲线与"字段来源诚实标注"存在张力，2.1 落地须讨论组显式裁决（建议显示层仿真+快照保真分离）** |
| 令牌补充式限速（每 100ms 补 Limit/10、Sleep(16)，:996-1000、1779）+自适应速度下限只增不减（:319/1699） | DL-3 | 可移植映射 ISpeedLimiter；自适应下限须加衰减 |
| 错误聚合四步+处置建议+单击复制（:1591-1610；PageSpeedLeft:92-97） | DL-7 | **最低成本最高收益可移植** |
| State setter 双通道事件（UI 线程+工作线程，ModLoader.vb:83-109）+300ms 轮询+脏检查 | DL-6 | **行级翻转正解，直接照模式** |
| NetFile.Tasks 反向引用+按 LocalPath 去重（"文件为中心、任务为引用"） | DL-5 | 可参考=SWDM AppId 分组的同构物 |
| mod 更新检查五段链（触发=目录 mtime 指纹去重；双源并行指纹；双门=ReleaseDate+Hash；两级缓存 ModHash.ini+LocalMod.json **6h TTL**（按工坊频率重标定）；呈现=可更新计数 chip+行级按钮；一键更新含风险警告） | 2.1 新功能（sysfeat S3.4 系；端点换 GetPublishedFileDetails+time_updated+**内容/大小双门**避免只看时间假更新；触发改"进入库页+本地扫描指纹去重"） | 结构直接套 |
| PCL2 无实现可抄（G1 用户级暂停/G3 优先级/G6 瞬时峰值/G8 exFAT/自更新 OSS 桩化） | SWDM 自建或对标 IDM 原生设计 | **如实标注**；自更新对照 Velopack 不对标 PCL2 |

### 3.7 qa / research / docs 域任务

| 编号 | 任务 | 源 | 要点 |
|---|---|---|---|
| Q-验收 | 三层验收 | qa.md §5.1 | ①基础功能正常运行（列表/分页/刷新可用，失败显式错误不吞）②真实输入回归纳入（真源旅程，size>0 落盘口径，网络失败不误判"不可行"）③三原则落到用例（非必要不添加按键；加载/空/错态用户可感知；假绿治理 timeout→failure、demo 标题→failure、落盘按 PathService ApplicationData+"SWDM"） |
| Q-R16 | R16 全面按钮扫描矩阵扩展 | qa.md §5.1 | 2.0 基线 8 页 217 元素→2.1 新分区页（NewsPage_*/PricePage_* 契约前缀）+所有次级页面按钮全量；每钮三断言（真实有效+反馈+截图存档点击前后各一帧归 `docs/process/sweep_2.1/`）；**读图优先级最高**（多试几遍；仍失败归 `sweep_2.1/unread/`+报告写明路径交用户；提示词含"真实地客观地判断美观性；写出改进方向"）；几何量化降为辅助；IA 重构后按导航重组**全页重扫**（非增量补扫） |
| Q-死钮族 | 两族死钮风险增测（白天 FlaUI 专场） | qa.md §5.1 | Resume 活死钮断言=点击后任务状态真实变迁（不只 UI 文字）；9df149e 矛盾族断言=筛选/分页/Reload 命令数据变化后可用性刷新；两族均按 R16 三断言 |
| Q-IA | IA 预警红线 | qa.md §5.3 | 现有 e2e 七通链因 IA 重构**结构性失效**，退役为 2.1 前基线对照；新主旅程"选游戏→进入当前游戏工作区→各分区"P0 白天 FlaUI/物理输入专场；切换节点按键有效性全量重验 |
| Q-价格 | 价格测试策略 | qa.md §5.2 | 字段来源标注正确性必须可测（假数据/ITAD-LLM 混标/缺时效/缺置信=failure 用例）；LLM 幻觉呈现为确定事实=failure 判据写死；双渠道各自落盘口径+限流实测标定（不照搬 storesearch 429 参数） |
| Q-发布门 | 迭代四要素回归门排期 | qa.md §5.4 | 构建 0-0 持续化（半 CI 化+错峰）；逻辑回归随功能滚动+关联交互（新闻→游戏上下文→下载入库；价格→游戏工作区）随迭代全量，发布前连续两轮绿；E2E/扫描白天专场；桌面启动存活+Velopack 静默装（发布前一周 ASCII 路径专场）；版本三同步收口 2.0.2→2.1.0 |
| Q-关机 | 发布门收口六条 | qa.md §8 | 见 §8 |
| RS-2 | Wave 2 复验轮（白天，17 项） | research.md §2.1 | workshopfetch FAQ/三仓库活跃度与源码级机制/GOG Galaxy·Steam 桌面库·Playnite Fullscreen 详情分区/ITAD 网站视觉+SteamDB 图表形态/ITAD_lookup 匿名可用性/mcnews/MCBBS/游民/3DM RSS/GitHub 新闻聚合换关键词复搜/参数 P1+P2+P5 白天复标定；**复验前不得下"不存在/不可行"结论** |
| RS-3 | Wave 3 参数重标定分发 | research.md §2.6（26 项总表） | 随相关域"计划先行"逐项实测落地：steam-net（AL 门控边界/节流/退避/冷却/熔断/truststore/HTTP2+ETag/ITAD 限流与缓存 TTL/200 gid 批量）、dl-kernel（steamcmd 超时/并发 AIMD/连接池隔离）、core（AsyncCache TTL/持久化）、sysfeat（新闻轮询 15-30min 起评/版本字符串上限 1000/LLM 置信度与刷新频率/UI 刷新节流 500ms-1s/内容延迟容忍 5-30min）、gui（动画时长族/防抖/球体过场）；纪律=移植前实测+先问"能否更短/更小"；持续 GitHub 扫描（主动调研规则）；README 维护最佳实践卡片 |
| RS-更正 | 三条推翻结论回写 | research.md §1.3.4 | X-Requested-With 豁免→现为 429；IPublishedFileService 匿名→401；requiredtags 链接→从未存在（Wayback 三快照实证）；+legacy/research 索引修正（交接 §E 索引路径错误，实体在 legacy/research/） |
| D-资产 | 文档资产清单维护+对账 | docs.md §1.2/§2.3 | 二分原则（过程证据/当前规范/基准数据）+文件头状态标注模板+`process\archive\<版本>\` 结构 2.1 首次迭代收尾搭建+每周对账（spec 头部 vs Directory.Build.props） |
| D-HANDOVER | HANDOVER 刷新+归档警示文件头 | docs.md §2.4 | 即时加"2026-10-08 归档版·版本锚点与团队段过时"警示；2.1 收尾（关机前）刷新必刷小节+结构性重写（e2e 七通链按新主旅程、团队段按 8-leader 制、§1.3 十五条失真清单逐条消账）+旧版归档 `docs\archive\HANDOVER_NEXT_AI_<版本>.md` |
| D-批次 | 规格五件套头部状态标注+版本足迹 | docs.md §2.5 | P2 优先级，2.1 开发前，依赖议题②机制 captain 认可 |

---

## §4 验收判据（qa 三层验收 + 专项）

1. **三层验收**：基础功能正常运行 / 真实输入回归纳入 / 三原则落到用例（Q-验收，qa.md §5.1）。
2. **R16 sweep 扩展**：217×8 → 含新分区页（NewsPage_*/PricePage_*）+所有次级页面按钮全量；每钮三断言（真实有效 enabled 有依据、点击产生可见反馈、截图存档点击前后各一帧）；截图归 `docs/process/sweep_2.1/`；**IA 重构后全页重扫**（按新导航重组，非增量补扫）；读图失败项归 `sweep_2.1/unread/` 并报告写明路径（用户纪律条款 3）。
3. **假绿治理**：timeout→failure、demo/示例标题→failure、落盘按 PathService ApplicationData+"SWDM"；新测试只能 [Fact]/[Theory]+InlineData（MemberData/ClassData 静默 skip 假绿，XD2）；守护测试不得复制产品常量（XD7 漂移盲区——须断言运行期行为或共享单一常量源）；颜色守护补 .cs 扫描（XD8：HomeSphereControl.xaml.cs:104 #3ED598 绕过 XAML 级扫描）。
4. **按键与设计有效性纪律**：每一个按键和设计元素在每一个页面下真实有效且经用户端（真实鼠标/键盘）测试；非必要不添加；无效/死按键禁止交付（用户 2026-10-04 纪律）。
5. **字段来源标注可测**：ITAD/LLM 混标、缺时效、缺置信=failure；LLM 幻觉呈现为确定事实=failure 判据写死（qa.md §5.2）。
6. **GUI 外观一律经读图引擎或用户验证**（用户 2026-10-09 纪律）；读图提示词含"真实地客观地判断美观性；写出改进方向"。

---

## §5 验证方式

1. 对接 test_system_2.0 §6/§7 全量回归（含新增功能与功能间关联交互，不测改动点）；基线=Core 72/0+Downloads 84/0+Steam 174/0（含 Online）+Ui 逻辑层 15 前缀 161/0/0（qa-lead 23:05 权威复测确认，零回归）。
2. **连续两轮绿**为发布前置（迭代四要素第 4 条：bug 测试员连续两轮复测无异常）。
3. **TMP 工作区化**治 ACL 假红：%LOCALAPPDATA%\Temp 沙箱只写 ACL 假红（首跑 12 例+9 例）经 TMP 重定向后全绿——先治环境再判 bug。
4. **串行构建锁**：并行 dotnet 致 obj 锁竞争+交叉产物污染基线（XD5）；qa 复跑须单一构建许可，他域自跑数字不采信；qa 复检与域 owner 错峰。
5. **白天物理输入实测**：e2e 类/按钮扫描/桌面启动存活（沙箱前台锁吞点击+无交互桌面 UIA 挂=环境门，非产品缺陷）；命令口径强制 `cmd /c "... > out.txt 2>&1"`（PS 级 `>` 写 UTF-16 判 binary，XD3）；`&&` 在 PS 5.1 层非法。
6. 讨论=全量回归+三原则评审+版本号+两轮复测（四要素）随每次迭代执行，非仅收尾。

---

## §6 跨域依赖图（2.1 编号附件式 DAG · 与 architecture_2.0 §6 已归档基线 v2.3 的关系=**不重写 v2.3**，增量表用「影响 2.0 模块」列对账——captain 22:52 裁决）

**节点**：core C1-C6 · sysfeat S0-S7 · steam-net SN-1~16 · dl-kernel DL-1~9 · gui G-R01~R16/G-IA/G-新闻/G-价格/G-按键/G-舒适 · qa Q-* · research RS-* · docs D-*。

**边清单（每条带源）**：

| 依赖方 → 被依赖方 | 事项 | 影响 2.0 模块 | 源 |
|---|---|---|---|
| G-IA → C3 | CurrentGame 会话原语 | 新增 Core Domain | gui §6.1 |
| G-IA → S1.1/S1.3 | VM 状态机+分区 VM 族 | App ViewModels | gui §6.1 |
| G-新闻 → SN-7/SN-8 | 新闻数据源+限流护栏 | 新增 Steam 新闻客户端 | gui §6.2 |
| G-新闻 → S3.1/S3.2 | 新闻 VM+NewsService 装配 | 新增 App 服务 | gui §6.2 |
| G-新闻 → DL-4 | 新闻配图小图直下 | Downloads Providers（HttpDirect） | dl-kernel §7.1 |
| G-价格 → SN-9 | ITAD/LLM 数据源契约+DTO | 新增 Steam/Prices/ | gui §6.3 |
| G-价格 → C2 | Money/PriceSnapshot/PriceSource 值对象 | 新增 Core Domain | core C2 |
| G-价格 → S4.1 | 价格 VM 族 | 新增 App VM | sysfeat S4 |
| S0.1 → S1.1/S2.1/S3.3 | config 单写者=持久化前提 | App Configuration | sysfeat P0-1 |
| S0.2 ↔ SN-3/SN-13 | 装配断链四客户端：sysfeat 修 AppHost 装配，steam-net 收紧 ctor 契约 | AppHost+Steam 客户端 ctor | steam-net §2.6 captain 裁决 |
| S1.2 → G-R01/G-R05 | 确认即 Bind=IA 断点修复 | App GameSelect | sysfeat P1-7 |
| S2.x → §五 契约（gui） | R12 卡片视觉契约 | SphereHome 视图 | sysfeat §五 |
| S5 ↔ DL-6 | Resume 接线（VM 侧+总线事件侧） | Downloads Scheduler+App Row VM | dl-kernel §3.4 |
| DL-2 → core Backoff* | 重试退避接入（现零消费=死配置） | Core SteamOptions | dl-kernel DL-2 |
| DL-3 → core DownloadOptions | 双真源裁决（域内 const vs Options） | Core Options | dl-kernel §6 |
| DL-4 → core 枚举+DownloadTask URL 字段 | HttpDirect 成员+URL 直链字段（现 GetDirectUrl 用 PreviewUrl 冒充=过渡 hack） | Core Domain | dl-kernel §7.1 |
| SN-9 → core ICredentialStore | ITAD key 存储（DPAPI 已有直接用） | Core Credentials | steam-net §9 |
| SN-9 → sysfeat 设置页两入口 | ITAD key 配置+注册引导链接 isthereanydeal.com/apps/my/ | App Settings | steam-net §9 |
| G-IA ← research M2/M3 + digest_C | 同构基线+四架构契约 | — | gui §6.1/research §2.4 |
| research 参数表 → 五域 | 26 项参数重标定分发 | 跨域参数族 | research §2.6 |
| qa → 全开发域 | bug 归属制（原作者修自己的域） | — | qa.md §一 |
| R5/R12/R15 → 支柱① | 与 IA 重构同源 | — | captain 22:31 |
| R14 → HomeSphere | 与现有资产同源 | — | captain 22:31 |
| docs ↔ 全域 | 失真清单消账+spec 对账+HANDOVER 刷新 | docs/ | docs.md §1.3/§2.4 |
| D-08/债#4 → G-R07/R15 | 全链动画参数重标定+SphereProfile 接线 | Common.xaml+Navigation | gui §5.4 |

---

## §7 迭代四要素排期（目标版本 **2.1.0**，Minor 位特性发布——captain 22:52 裁决）

1. **全量回归**（含新增与关联交互）：四驱动+Ui 逻辑层全口径+新增任务测试；e2e 覆盖 IA 新链（选游戏→分区→新闻/价格→下载）；七通链退役为对照。
2. **讨论组三原则评审**：精简/用户体感/基本功能——对 S0-S7/G-* 任务做删改增评估（M2 封顶解锁/M9 抽屉取向/M7 行级按钮组形态/M8 toast/D-10 示例入口/伪造进度曲线张力/R15 布局分歧/涨跌配色 B9=待裁决项先裁后增）。
3. **版本号+清晰可追溯变更记录**：版本三同步=Directory.Build.props（唯一事实源，csproj 无版本字段=设计）→CHANGELOG 顶条（条目格式 `## [x.y.z]·日期·主题`+四要素+分类+任务来源（2.1 DAG 任务号）+commit+验证证据）→tag v2.1.0；Velopack/props 同源；失同步检测=发布门脚本核对 props Version==CHANGELOG 顶条==最新 tag；变更记录须标注字段来源（真源/示例/回退）与弯路复验结果。
4. **最终交付**：讨论组一致认为可交付 + bug 测试员连续两轮复测均无异常。
5. **发布门时点与责任人**：发布门后 qa-lead 改 props+CHANGELOG、captain 打 tag；发布前一周=桌面启动存活+Velopack 静默装（ASCII 路径专场）+release 发布+tag 推送；qa 复检与域 owner 错峰（构建锁）。

---

## §8 关机令收口条款

- 用户原话：**「开发完成后自动关机」**（2026-10-08 由 captain 下达授权链：方案认可→进入 2.1 开发→完成后自动关机）。
- **2026-10-09 用户更新规则（以此为准）**：**仅当一次版本更新完成（发布）之后才允许关机；其他任何时候不关机。** 触发链发射条件修订为"2.1.0 发布完成后"。
- 触发链：DEV_PLAN_2.1 经 captain 认可（=最后一道规划门）→ 2.1 开发 → 全部任务完成+迭代四要素齐（全量回归连续两轮绿+讨论组三原则评审通过+版本号 2.1.0 三同步+CHANGELOG）+ **复检（qa 发布门关机前六条清单）** → 执行。
- qa 关机前六条（qa.md §8，逐条绿才执行）：①全量回归连续两轮绿（含新闻/价格/IA 关联交互）②讨论组三原则 2.1 范围评审通过（新闻精简性/价格 LLM 呈现规范/IA 范围裁决）③版本三同步 props 2.1.0+CHANGELOG+tag v2.1.0 ④桌面启动存活+Velopack 三资产（ASCII 路径专场）+release 发布+tag 推送 ⑤R16 按钮扫描矩阵全绿（有效+反馈+截图存档）⑥bug 员连续两轮复测无异常。
- 命令：`shutdown /s /t 60`；取消方式：`shutdown /a`（60 秒窗口内）。
- 执行归属：**qa 域发布门**（六条齐→执行；任一未绿=禁止关机，上报 captain）；docs 域负责在 DEV_PLAN_2.1 与 HANDOVER 收尾文档中保留该条款的可追溯记录。

---

## §9 待裁决清单（显式挂起项 · 未裁决前不进开发实现）

**A. gui §7 六项（源 gui.md §7）**：①测试归属（ModDetail/StickyDownloadBar 控件 vs VM+UiTests 子目录）②新闻/价格 VM 与数据服务域归属（sysfeat 或新域）③**R7/R8/R9 动画验收口径=2026-10-09 用户裁决：以现 PCL2 式过场为准**（G-R07~R09 依此量级执行，参数须实测重标定）④串行构建窗口排程与各域构建请求入口 ⑤关机令触发链执行细节（用户已授权，条款已写 §8，2026-10-09 更新=仅发布后关机）⑥涨跌配色直觉裁决（B9）+阅读态字号实测排期（C8）。

**B. 本地大模型渠道形态（2026-10-09 用户最终裁决=在线 API"只做接口"）**：
- 采用**在线 API**（OpenAI 兼容云端端点），**但 2.1 只做接口与入口，不预置默认端点/密钥**：PriceChannelRouter 双渠道路由+LLM 适配器实现（标准 OpenAI 兼容 /v1/chat/completions 契约+超时+降级标注），设置页 BaseUrl/Model/ApiKey 三入口=**用户自填**，留空=该渠道禁用并在 UI 显式标注"未配置·不可用"。不申请、不存储任何默认密钥（密钥防泄漏纪律）。

**C. 已裁决挂起项**：CommunityToolkit.Mvvm（8.4.x 决策 9 与 ViewModelBase.cs:9 手写 INPC 矛盾=**挂起标注**——captain 22:52 裁决"2.1 无变更需求时不动"，列议题区供开发期评审，不预立项；docs.md §4）。
**D. 其余开放项**：demo/ 5 tracked 悬空删除待用户确认（captain：保持不动，运维清单上报）；PCL2 伪造进度曲线张力裁决（显示层仿真+快照保真分离建议）；ITAD key+client_id/secret 已由用户提供（2026-10-09，存本机 %LOCALAPPDATA%\SWDM\itad.key，不进代码库——密钥防泄漏纪律），overview/v2 等待复验解除阻塞；country=CN 是否返回 CNY 待带 key 复验（不符则 country=US 兜底+显式标注币种来源）；本地缺 v2.0.1/v0.6.0-pre tag（远端齐，白天 `git fetch --tags` 补，非阻塞）；`/games/lookup/v1` 路由存活已白天实摸确认（405+403=存活非死链，查询需 key）。**Steam Web API:2.1 不申请**（匿名+社区 HTML 通道已验证全链路；且分发产品不得内嵌个人 key,只能用户自填=收益低于成本；列为未来加固项，触发条件=Valve HTML 结构频繁变更）。**LLM 在线 API:2.1 只做接口与用户自填入口，不预置密钥**。

---

## §10 风险登记（docs.md §3 十条为基础 + gui §4.2 遗留 5 条并入 + 新增）

| # | 风险 | 等级 | 说明与缓解 | 源 |
|---|---|---|---|---|
| R-1 | IA 重构贯穿风险 | 高 | 导航/测试基线变化贯穿全域；e2e 七通链结构性失效；各域须显式列影响；新主旅程 P0 | docs.md §3 |
| R-2 | ~~R 判定矩阵未填~~ → **已解除**（v0.7 终判定稿） | — | gui wave2b/wave2c 已回收吸收；docs.md §3-R2 关闭 | gui.md §4 |
| R-3 | 范围演进失控 | 中 | 2.1 已两次扩容；待定需求区+认可门纪律缓解 | docs.md §3 |
| R-4 | 三处矛盾待收口 | 中 | 过场 110/30（Common.xaml 唯一真源，数值待新栈重标定）；origin/main=925d0d9（0fe2624=tag v2.0.2 所指）；AsyncCache TTL=逐调用参数（300s 消费方在 Core 外） | docs.md §3 |
| R-5 | demo/ 悬空删除 | 低 | captain：保持不动待用户确认 | docs.md §3 |
| R-6 | 本机缺 tag | 低 | 白天 `git fetch --tags` | docs.md §3 |
| R-7 | ~~sysfeat 信息二手~~ → **已解除**（sysfeat v0.2 定稿） | — | docs.md §3-R7 关闭 | sysfeat.md |
| R-8 | digest_C 网络降级 | 低 | 其 C/D 级条目标待复验，不可降格为事实 | docs.md §3 |
| R-9 | 并行协作机制坑 | 低 | 构建锁 XD5/UTF-16 重定向坑 XD3/out.txt 并发覆写（用唯一文件名规避） | docs.md §3 |
| R-10 | Downloads TrueException | 低 | 干净串行未复现已结案=环境噪音（dl-kernel §5.1 双证） | docs.md §3+dl-kernel |
| RG-1 | **R12 图标三偏差=唯一关键缺口** | 中-高 | 图标位置/尺寸/hover Z-order 待 v8/v9 轮 `e2e_shots/01_home_sphere_182753.png`+`183937.png` **绑定态**截图；处置=日间重读或用户实机抽查（shots_unreadable/ 同款流程） | gui §4.2-1 |
| RG-2 | **R13 圆角视觉不可判** | 中 | 视觉引擎明确无法从截图量化圆角像素值→按条款 4 保持"部分"（≠否定）；文本证据债#3/SwdmCard 硬编码 5 仍在，2.1 改绑令牌时用代码审计闭环 | gui §4.2-2 |
| RG-3 | **R15 未实现** | 中 | 球体透视后移虚化=无任何实现/接线记录；SphereProfile 未接线=D-08/债#1；2.1 接线球体退场相+按原文设计 | gui §4.2-3 |
| RG-4 | R2 缩略图渲染证据缺 | 中 | 详情页无封面无占位已证；2.1 真实条目走一次+截图补；三通道/缓存规格三原则裁决（实现或裁剪） | gui §4.2-4 |
| RG-5 | R5/R7-R9 方向性证据待日间 | 中 | 读图不可证无录屏；PCL2 参数输入已备（M1-M2/M11-M12，**须实测重标定**） | gui §4.2-5 |
| RN-1 | ~~本地大模型渠道形态未裁决~~ → **已解除**（2026-10-09 用户裁决=在线 API；BaseUrl/ApiKey 待用户提供） | — | SN-9 LLM 侧完整实现；缓解=接口先行+防线先做（§9B） | 本计划更新 |
| RN-2 | ITAD key 依赖+币种未复验 | 中 | 价格主端点全需 key（403 Missing api key 固定契约，禁止重试/退避→立即失败引导填 key）；country=CN 是否返回 CNY 待复验（兜底 US+显式标注）；限流 1000/5min 待带 key 渐进加压实测 | steam-net §2.4.1/§8 |
| RN-3 | LLM 幻觉呈现为确定事实 | 高 | 防线=幻觉铁门（永不出 Verified）+±50% 离群丢弃+措辞纪律+三级降级阶梯+qa failure 判据写死；多级冗余 | steam-net §2.4.2+qa §5.2 |
| RN-4 | PCL2 参数移植风险 | 中 | 24+ 项 VB 栈参数（64 线程过激+429 高危/退避偏保守等）全部「须实测重标定」；不照抄清单 8 条纪律性标注 | dlk_pcl2_ref §3/§6 |
| RN-5 | 读图引擎间歇返妄 | 中 | shots/ 5 张零可用（2 失败+3 返不可能内容）vs e2e_shots 可读=间歇性/批次相关；缓解=多试几遍+fallback 条款（几何量化+用户真机抽查）不卡计划 | gui §4.1 |
| RN-6 | 硬 kill 续传静默损坏 | 高 | ResumeStore↔OffsetFileWriter 64KB 缓冲漂移+无 final checksum（B 级推断）；DL-1 P0 处置：进程级 kill 用例+整文件校验（PCL2 整文件 SHA 范本） | dl-kernel §5.2-L1 |

---

## §11 附录 · PCL2 参数来源总表（机制 | 源 file:line | 参数须实测重标定）

| 机制 | 源（PCL2_ref · 只读） | 落点 | 标记 |
|---|---|---|---|
| 页面过渡 110ms 交换+30ms 凝实（双通道 AaCode） | FormMain.xaml.vb:1489-1540（M1 表注 :1503-1539）；SWDM 侧 Common.xaml:36-37 swdm-MotionPageOut=110ms/MotionPageIn=30ms+PageNavigationService.cs:15 注释 | G-R07/债#4 | **参数须实测重标定**（PCL2 栈经验值，gui.md D-08 同源；110/30 与 350ms 标题层/-25/+12/-18 位移/25ms 与 Max(15-Id,7)*2 交错/400ms 防闪烁门/TextBlock 0.6 透明度全部重标定，gui_pcl2_ref §2.1 ⚠ 清单） |
| 标题层主→子 X+12 InFluent 150ms+fade；子→主 X-18 退场 | FormMain.xaml.vb:1423-1433（:1428-1429）、:1544-1561（:1552） | G-R08（M11 相序补位移） | **参数须实测重标定** |
| MyPageLeft 列表逐项 -25→+20 OutBack 交错+`Max(15-Id,7)*2` 递减无封顶 | MyPageLeft.vb:16-83（:29-57 列表/:41-45 位移） | G-R08/G-R09（M2，封顶是否解锁须讨论组先裁后增） | **参数须实测重标定** |
| MyPageRight 逐帧增量滚动（300ms OutFluent 指数 6；多次滚轮叠加不重置；Storyboard 不可中途叠加 delta） | MyScrollViewer.vb:22-35；ModAnimation.vb:805-851（AniStart 独立线程 1ms 轮询）、931-1064（AniRun `property += Lerp(0,Value,Ease.GetDelta(t1,t0))` 逐帧增量+RealOffset 标量） | M5/M6→SmoothScrollViewer（SWDM 现用 QuinticEase `^5` 近似=债#16；Quintic 单调减速≠回弹，禁充当） | **参数须实测重标定** |
| AniEaseOutBack 公式 `1-(1-t)^p·cos(1.5πt)`（功率枚举 Weak2/Middle3/Strong4/ExtraStrong5；"有效时间 1/3"=过冲在最后 1/3 时长段）+OutElastic 镜像 | ModAnimation.vb:536-742（OutBack :674-684；InBack :660-669；OutElastic :732-742；OutFluentWithInitial :638-654） | G-R10（M4 **必做**：自研缓动函数类） | **参数须实测重标定**（曲线采样比对 0/1/0.5/1 点+过冲峰值与时刻） |
| MyImage 回退链：7 天 TTL+稳定哈希键+NoIcon 占位+`{Source,FallbackSource}` 顺序回退+非 UI 线程读盘+无淡入 | gui_pcl2_ref.md §1.4（**未核实：该节未给 file:line**——需时回查 PCL2_ref MyImage 源文件） | G-R02（R2 缩略图三通道/缓存规格裁决输入）；SWDM 建议增量 150-200ms 淡入须与交错封顶叠加实测 | **参数须实测重标定**（含源行号未核实声明） |
| HSL 8 档 L=25/45/55/65/80/91/95/97（ColorBrush1-8+ColorObject1-8 双形式；运行时重写字典即时传播；无暗色） | ModSecret.vb:55-133 | G-R11（SWDM 侧=Light/Dark 各 25 对令牌，**"8 级色阶"断言不成立=实 6 级 surface/4 档 z 轴**，按 6 级口径录用） | **参数须实测重标定** |
| 悬停三族（MyCard 90ms 阴影 0.07→0.4/MyButton 100-200ms 色阶/MyListItem 120ms 气球+缩放 0.75→1/IconButton 1.05 250ms OutBack；**全库无 Y 轴位移抬升**） | MyCard.vb:66-73,175-187；MyButton.xaml.vb:72-108；MyListItem.xaml.vb:546-606；MyIconButton.xaml.vb:77 等 | G-按键/M7（SWDM SwdmCard 现状与此同源） | **参数须实测重标定**（90/100/120/180/192/200/250ms 与 1.05/0.98/0.75 缩放比+25px/按钮 padding） |
| 抽屉/Toast（左栏宽度伸缩 180ms OutFluent(ExtraStrong)+阴影联动；顶部 toast OutElastic 双段 400/200ms+收高 100ms+停延 `(800+Clamp(len,5,23)×180)×AniSpeed`） | FormMain.xaml.vb:1564-1592；ModMain.vb:93-130 | G-R07（M8/M9；**PCL2 无竖向下拉抽屉**——按竖向语义实现须自研，先裁后增） | **参数须实测重标定**（180ms/ExtraStrong 指数 5/弹性双段/停延系数 180ms/字） |
| 加载态（LoaderWait 400ms 防闪烁门；MyLoading 镐头 350/900/900ms；错误态红 X OutBack 400ms+Click 重试；**无骨架屏**） | MyPageRight.vb:173-348（:184 防闪烁门）；gui_pcl2_ref §1.3 | S3.1/S3.5（PageBase 状态机已同构=M3；骨架屏=SWDM 自研增量） | **参数须实测重标定** |
| 下载引擎族（动态分裂 60% 处/最小碎片 256KB/不分割 1MB/全局 64 线程/管理线程 20ms/速度 200ms 30 点滑窗/EMA 0.9+0.1/`^0.9` 进度 5-98%/限速 100ms 补 Limit/10+Sleep16/自适应超时 clamp(15s)×(1+Fail)≤30s/慢速掐死 >5s 且<1K/s/重试 3 轮 10s-30s-4s+500ms 与 429→10s/合并重试 ≤3 次 500ms/失败门限公式/磁盘预检 1.1×+5MB(>50MB)/mod 更新缓存 6h） | dlk_pcl2_ref §3 参数表 16 行逐条（ModNet.vb/ModLoader.vb/Settings.vb/PageSpeedLeft 行号见该表） | DL-1~DL-7+mod 更新五段链 | **参数须实测重标定**（VB→C# 栈与 BMCLAPI/MC 生态 vs Steam CDN 限流差异；24+ 项先问"能否更短/更小"；64 线程/500ms/10s 偏保守=不照抄） |

**不照抄清单（纪律性标注，dlk_pcl2_ref §6）**：①原生 Thread 体系②新任务清空缓存目录③自适应速度下限只增不减④64 线程默认⑤域名硬编码禁多线程清单（应以 RouteToFallback 语义替代）⑥BMCLAPI 特例与 100ms 节流⑦自更新 OSS 桩化（对照 Velopack）⑧伪造进度曲线（与字段来源诚实标注存在张力，须讨论组显式裁决）。

---

> 文档结束 · docs-lead 起草 · 2026-10-09 01:56 · 下一步：captain 认可（最后一道规划门）→ 2.1 开发（指挥链：方案完成→开始 2.1 开发→完成后自动关机）· R1-R16 判定引用 gui.md v0.7 终判原值不改判 · 全任务行源=各域定稿报告 §+任务 ID · 二手采信链=域报告→raw→代码 · 本轮零产品代码零 commit。