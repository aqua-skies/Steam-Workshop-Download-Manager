# SWDM 2.1 · PCL2 下载实现参考（dlk-pcl2-ref）

> 生成：2026-10-09 00:58 · dl-kernel-lead · 任务来源：captain 转用户指令（研究 PCL2 下载实现原理→SWDM 2.1，**不照抄、保证效果一致**，对标 IDM 体感）
> 源码：`C:\Users\Lenovo\Desktop\程序设计\PCL2_ref`（只读，全程未改一字）。核心文件：`Plain Craft Launcher 2\Modules\Base\ModNet.vb`（1933 行·引擎本体）、`Modules\Base\ModLoader.vb`（791 行·任务编排）、`Pages\PageSpeedLeft.xaml.vb`（任务管理 UI）
> 执行：dlk-pcl2-engine（64e0291e）+ dlk-pcl2-queue（022817fc），子域不重叠，全程静态只读、无构建无运行
> 姊妹文档：research 域 `docs/research2/notes/digest_2026-10-08_PCL2_source.md`（资讯生态/IA/mod 库指纹横向视角）——与本文件下载内核视角互补，引用数值以本文件+research.md §2.7 校对口径为准，且**全部须实测重标定**
> 证据强度：A=file:line 实证；推断已标注（**溯源诚实性**：`FileChecker`/`FileUtils` 类定义不在克隆中——MeloongCore submodule 目录为空，其语义系 12+ 调用点推断，未读方法体）

## 0. 摘要

PCL2 引擎是**"进程内、文件级、动态分片的穷线程池"**：动态分裂+全局 64 线程配额+四层重试+整文件校验+滑窗速度+令牌限速，工程质量高。但**它不是 IDM 体感的完整答案**——PCL2 **没有**：用户级暂停（只有丢弃式取消）、优先级/插队、瞬时/峰值速度、跨进程/跨次续传（新任务清空缓存目录）、exFAT 处理、完成后动作/hooks/系统通知、启动器自更新（OSS 克隆整体桩化）。SWDM 的 IDM 差距 **G1/G3/G6/G8 在 PCL2 中无实现可抄**，需自建；可直接照效果移植的是：**四层重试轮廓（G2/DL-2）、整文件 SHA+size 校验（G7/DL-1）、30 点滑窗速度+非线性进度（G6）、令牌补充式限速（G4）、错误聚合四步（G5/DL-7）、State 双通道状态事件（DL-6）、mod 更新检查五段链、伪造进度曲线体感工程**。参数 24+ 项全部标「须实测重标定」（VB→C# 栈、PCL2 面向 BMCLAPI/MC 生态与 Steam CDN 限流特征不同）。

## 1. 引擎机制（dlk-pcl2-engine 产出）

**1.1 多线程分片（动态分裂，非静态切分）**：分片=NetFile（单文件）内 NetThread 链表（ModNet.vb:428-575）。文件 <1MB 或大小未知不分割、内存收集（`IsNoSplit`，:674-682）；速度不足时从**未完成最大的碎片**尾部 60% 处分裂（:855-862）；最小碎片 256KB（:772、861）。并发=**原生 Thread**、BelowNormal 优先级（:871），全局上限=64 线程（Settings.vb:117）**【须实测重标定：64 对 Steam CDN 过激、429 高危】**。首线程不发 Range（:917）；Range 支持探测失败→`RangeNotSupportedException`→源降级单线程（:964-971、1079）；域名级禁多线程黑名单（:853-854）；读取缓冲 16KB 流式（:991-992）。**作者自留 FUTURE**（:856）："下载引擎重做，按平均链接时间和线程下载速度开启多线程"=当前分片策略**未完工态**，SWDM 只参考"按需分裂"思想。

**1.2 断点续传（进程内、字节级、单次会话）**：`TryBeginThread` 找 `State=Canceled AndAlso DownloadUndone>0` 的线程，从 `DownloadStart+DownloadDone` 断点发起新 Range（:842-847）；旧 Canceled 线程 tmp 保留，Merge 按链表顺序拼接各线程字节（:1188-1203）=**失败字节进程内无损接力**。tmp 文件 `{PathTemp}Download\{FileUuid}_{ThreadUuid}_{随机}.tmp`（:984）。**无跨进程续存**：`NetManager.Start` 每开始新任务**删除整个 Download 缓存目录**（:1805-1816），崩溃即全丢。全文件兜底 `Retried`：全源失败→"单线程逐源重试"，已下字节丢弃重下（:1105-1120）。段状态机 NetState：WaitingToCheck(-1)→WaitingToDownload(0)→Connecting(1)→Reading(2)→Downloading(3)→Merging(4)→Finished(5)/Canceled(6)（:373-406）。**对 SWDM**：断点线程复用思路可借；**清缓存=必须避开的设计**（DL-1 持久化续存方向正确，ResumeStore 已有雏形）。

**1.3 校验（整文件级）**：FileChecker 数据来自清单（Mojang sha1+size、Authlib sha256、CurseForge/Modrinth，推断见文头）；时机=①响应头 ContentLength 预检（:941-947）②**合并完成后整文件校验**（:1205）；失败→Merge 重试 ≤3 次（500ms 线性退避，:1233-1235）→删文件、禁源、从头重下（:1243）。**无分段校验**。**对 SWDM**：整文件 SHA+size+失败重下=**DL-1 final checksum 直接移植范本**；分段校验为 SWDM 新增。

**1.4 速度计算与平滑**：全局速度 **100ms 采样、30 点（约 3 秒）线性衰减加权平均（权重 30→1，:1683-1696）**；线程/文件级 >200ms 惰性重算（:522-532、708-718）；**进度非线性** `1-(1-x)^0.9` 压到 5%~98%（:739-743，缓解"卡 99%"）；任务栏 EMA 0.9+0.1 仅增长平滑（ModLoader.vb:695-698）；UI 节流 300ms（PageSpeedLeft:2、18）/统计 100ms（:1781-1789）。**无瞬时/峰值速度字段**。**对 SWDM**：平滑体系纯数学可移植；瞬时/峰值为 G6 新增字段。

**1.5 暂停/重试**：**无用户级暂停**（任务卡片只有取消，PageSpeedLeft:187-197；取消=丢弃字节+Reset，:1267-1283；跨任务共享 NetFile 先移除不误伤，:1269-1270）。四层重试详见 §2.2。自适应超时 `clamp(平均建连,15000)*(1+FailCount)`≤30s（:909）；慢速掐死（包间隔 >5s 且 <1K/s，:1025-1027）；请求级三轮 10s/30s/4s+500ms、429→10s（:44-88）；强制失败门限 `min(10000,max(文件×8,线程×8+3))`（:1350）；错误聚合（:1591-1610）+失败卡片单击复制（PageSpeedLeft:92-97）；退出保护弹确认框（FormMain.xaml.vb:554）。

**1.6 其他**：**限速**=用户可调滑块 42 档（默认=无限制），令牌补充式——每 100ms 补 `LimitHigh/10` 字节，余量 ≤0 时 Sleep(16)（:996-1000、1779），运行时改设置清缓存重读（:341）。**自适应速度下限**=近 1 秒均速×0.85 超过则提升（**只增不减**，起步 256K/s，:1698-1703、319）——**谨慎移植，须加衰减**。**磁盘**=tmp+合并；>50MB 双盘预检（缓存盘 1.1×+目标盘+5MB，:951-961）；**无稀疏、无 exFAT 处理**。**已存在文件复用**=按大小+哈希跨文件夹查同文件直接复制（:1509-1563，权重 0.2）+按 LocalPath 去重（:1399）。**进度事件**=LoaderBase.State setter 双通道（UI 线程 RunInUi+工作线程 RunInThread，ModLoader.vb:83-109）；LoaderCombo 按 ProgressWeight（预计秒数）加权（:478-482）=Block 链 DAG，**非优先级队列**。BMCLAPI 新线程后 sleep 100ms（:1744）。

## 2. 队列管理与 mod 更新检查（dlk-pcl2-queue 产出）

**2.1 队列并发模型（与 SWDM 不同抽象层）**：PCL2=**全局文件级线程池**（NetManager 两条管理线程 20ms 扫描，唯一上限 64 线程），任务无独立槽位；每任务内=动态分片+按速扩线程（<256KB/s 才追加）+自适应超时。**SWDM 调度槽=2 是任务级抽象**——参考时注意层级差；PCL2 的"全局池分摊"为 SWDM DL-3 提供"任务槽×段并发是否合并为单一全局配额"的替代路线（须实测标定）。

**2.2 四层重试结构（G2/DL-2 直接移植范本）**：① **API 梯度重试**=3 轮超时 10s/30s/4s+500ms 退避，403/404 不重试，429 sleep 10s（ModNet.vb:44-88）**【数值全须实测，先问"能否更短"】**；② **源级熔断**=错误特征禁源（416/502/404/403+429/连续失败计数，`FailCount>=clamp(ThreadLimit,5,30)` 且零进度，:1079-1084）；③ **单退化重试**=Retried 标记仅一次全源单线程回退（SourcesOnce，:1105-1120）；④ **任务级熔断阈值**=`min(10000,max(剩余×8,线程上限×8+3))`（:1350）。另有**计数回滚**（Reset 同步回滚全局 DownloadDone）保证失败不污染全局统计。

**2.3 错误可读四步（G5/DL-7，最低成本高收益）**：① 先过滤 IsCanceled/TimeoutException 无信息异常；② 聚合"文件下载失败：{路径}\r\n各下载源错误如下：{每源 GetDisplay+URL}"；③ 包装**带处置建议的中文消息**（"请稍后再试或用 VPN"）；④ 卡片错误文本**单击复制**。→ SWDM"scheduler 丢异常文本（dl-kernel.md L2）"补这四步即可对齐效果。

**2.4 DL-6 行级即时翻转正解**：**LoaderBase.State setter**——状态转移时同步 RunInUi raise OnStateChangedUi（+可选工作线程事件，ModLoader.vb:83-109）。SWDM"调度器状态转移不产生总线事件"缺口（dl-kernel.md §3.4）**直接照此模式**：在 DownloadScheduler 转移点同步总线报状态。任务管理页另有 300ms 轮询+脏检查（Tag=Progress+State）+页面不可见不刷新作兜底。

**2.5 DL-5 队列上下文同构物**：PCL2 任务上下文=`NetFile.Tasks` 反向引用列表+`AllFiles` 按 LocalPath 去重：新任务发现同路径文件在下载→两任务共享同一 NetFile 对象（**"文件为中心、任务为引用"**）=SWDM"消费侧按 entry.Task.AppId 分组过滤"最小侵入方案的同构物（dl-kernel.md §7.4）；PendingCount 修正↔FileRemain Interlocked+Reset 回滚口径。

**2.6 G3 明确结论：双方等同、无可抄**：PCL2 **无优先级/插队/置顶/手工排序**（LoaderTaskbar 严格 FIFO；Block/Show/ProgressWeight 都不是优先级语义）。亦**无**：暂停/恢复、完成后开目录/启动游戏/自定义 hooks、系统通知。启动器自更新在 OSS 克隆整体桩化（ModSecret.vb:147-163 空方法+FormMain:431"避免滥用隐患"）——**SWDM 自更新对照 Velopack，不对标 PCL2**。

**2.7 mod 更新检查链（五段结构=SWDM 2.1 组装范本）**：PCL2 有完整链（对象=Modrinth/CurseForge 本地 mod，非 Steam 工坊）：①**触发**=进入 mod 页+目录 mtime 指纹去重（LoaderFolderRun RunOnUpdated，无后台/启动轮询）；②**双源并行指纹匹配**（Modrinth SHA1 version_files/update_individual + CurseForge MurmurHash2 fingerprints）；③**比对=ReleaseDate+Hash 双门**（时间变了内容没变≠更新）；④**两级缓存**（ModHash.ini 哈希缓存+LocalMod.json **6h TTL**+版本号+失败不续期）**【6h 须按工坊真实更新频率重标定】**；⑤**呈现**=可更新计数 chip 条件可见+行级按钮（ToolTip 当前 vs 最新+时间跨度，左键确认框/右键更新日志）+批量按钮 IsEnabled=选中存在可更新项；⑥**一键更新**=风险警告（首次或 ≥15 个）→Temp\mods 下载→删旧→移入+文件夹锁（UpdatingInstanceModFolders）。→ **SWDM 2.1 time_updated 更新功能直接套五段结构**：端点换 GetPublishedFileDetails（匿名可用，1.x 期实证）+time_updated 一等字段+**内容/大小双门**（避免只看时间假更新）；触发改"进入库页+本地扫描指纹去重"；缓存 TTL 按工坊频率实测。

**2.8 体感工程（IDM 体感直接可抄）**：单文件显示进度=**伪造曲线**（连接 2-4%，中段 5-98% 缓出 `1-(1-p)^0.9`，Merging 0.99）；任务进度按 ProgressWeight=预计秒数加权；任务栏 0.9/0.1 单调 EMA；先全盘指纹复用跳过下载（同 path 同 hash 直接拷贝）。→ 把"看起来在动"工程化的实现；**注意与"字段来源诚实标注"原则的张力**：仿真属显示层策略，2.1 落地须讨论组三原则显式裁决（建议：显示层仿真+快照字段保真分离）。

## 3. 参数待重标定总表（VB→C# 栈与 Steam CDN 环境差异，全部须实测，先问"能否更小/更短"）

| 参数 | PCL2 值 | 证据 | SWDM 落点 |
|---|---|---|---|
| 全局线程上限 | 64（ToolDownloadThread=63+1） | Settings.vb:117 | DL-3（对 Steam CDN 过激、429 高危） |
| 最小碎片/不分割阈值 | 256KB/1MB | ModNet.vb:772/674 | DL-3、DL-4（印证 SWDM minSeg=1MB 方向） |
| 分裂点 | 未完成部分 60% 处 | ModNet.vb:862 | DL-3 |
| 管理线程轮询 | 20ms | ModNet.vb:1727 | DL-3 |
| 统计/UI 刷新 | 100ms/300ms | ModNet.vb:1783/PageSpeedLeft:2 | DL-6（SWDM 现节流 100ms 单层） |
| 速度采样/窗口 | 200ms/30 点线性衰减 | ModNet.vb:524、1683-1696 | DL-3（SWDM 现单系数 EMA 0.4） |
| 任务栏 EMA/进度非线性 | 0.9+0.1 / `^0.9` 映射 5-98% | ModLoader.vb:698/ModNet.vb:742-743 | G6 |
| 速度下限/提升系数 | 256K/s / 近1秒均速×0.85 | ModNet.vb:319/1699 | DL-3（须加衰减） |
| 限速补充/等待 | 每 100ms 补 Limit/10 / Sleep(16) | ModNet.vb:1779/997 | G4（映射 ISpeedLimiter） |
| 自适应超时 | clamp(平均建连,15s)×(1+FailCount)，≤30s | ModNet.vb:909 | DL-3（优于固定 30s） |
| 慢速掐死 | 包间隔 >5s 且 <1K/s | ModNet.vb:1025-1027 | DL-2 判定条件 |
| API 重试 | 3 轮 10s/30s/4s+500ms，429→10s | ModNet.vb:44-88 | DL-2（500ms/10s 偏保守） |
| 合并重试 | ≤3 次，500ms 线性 | ModNet.vb:1233 | DL-1（合并/校验重试） |
| 失败门限 | min(10000,max(剩余×8,线程×8+3)) | ModNet.vb:1350 | DL-2 |
| 读缓冲/磁盘预检 | 16KB / 1.1×+5MB（>50MB 才查） | ModNet.vb:991/951-961 | G8 |
| mod 更新缓存 TTL | 6h（+版本号+失败不续期） | LocalMod.json 层 | 2.1 更新检查（按工坊频率重标定） |

## 4. 映射表：PCL2 机制 → SWDM 目标 → 可移植性

| PCL2 机制 | SWDM 目标 | 移植结论 |
|---|---|---|
| 动态分片（最大碎片分裂+阈值+全局配额） | DL-3 | 机制可移植（HttpClient+Range）；数值全实测；静态 8 段→评估"动态分裂 or 全局配额"两路线 |
| 进程内字节级续传（断点线程复用+链表合并） | G1/DL-1 | 部分可移植（蓝本）；SWDM 需自建暂停状态机+持久化续存+final checksum |
| 新任务清空缓存目录 | G1 | **必须避开**（反面教材） |
| 整文件 SHA1/256+size+首头预检+失败重下 | G7/DL-1 | **直接可移植**；分段校验为 SWDM 新增 |
| 30 点滑窗速度+200ms 惰性+双层节流 | G6 | 可移植；瞬时/峰值字段双方都无（SWDM 新增） |
| `^0.9` 进度非线性+0.9 EMA+伪造曲线 | G6 | 纯数学可移植；显示层仿真须讨论组裁决（诚实标注张力） |
| 四层重试+自适应超时+慢速掐死 | G2/DL-2 | **轮廓整体移植**；数值全实测（先问能否更短） |
| 源级熔断+单退化兜底 | DL-2/G5 | 可移植；SWDM 单源（steamcmd 回退）退化为单源重试 |
| 错误聚合四步+单击复制 | G5/DL-7 | **可移植（最低成本最高收益）** |
| 令牌补充式限速+运行时可调 | G4 | 可移植，映射 ISpeedLimiter 注入点；steamcmd 链另想（进程单流不可控） |
| 自适应速度下限（只增不减） | DL-3 | 谨慎移植，须加衰减 |
| 磁盘空间预检 1.1×+5MB | G8 | 可移植；exFAT 零填充 PCL2 无（SWDM 自建） |
| State setter 双通道+300ms 节流+脏检查 | DL-6 | **可移植（行级翻转正解）** |
| NetFile.Tasks 反向引用+按 LocalPath 去重 | DL-5 | 可参考（文件为中心=SWDM AppId 分组的同构物） |
| LoaderCombo Block 链 DAG+ProgressWeight | — | 可参考（多步骤编排）；非优先级队列 |
| mod 更新五段链 | 2.1 新功能 | **结构直接套**，端点换 GetPublishedFileDetails+time_updated+内容/大小双门 |
| 全盘指纹复用跳过下载 | DL-4 相关 | 可参考（去重复用思路） |
| 用户级暂停/优先级/瞬时峰值速度/exFAT 提示/完成后动作/hooks/通知 | G1/G3/G6/G8 | **PCL2 无此实现**（如实标注，SWDM 自建或对标 IDM 原生设计） |
| 启动器自更新 | — | OSS 克隆桩化，不可研究；对照 Velopack |

## 5. 对 DL-1~DL-9 的实现输入（逐条）

- **DL-1**：断点线程复用蓝本+整文件校验补 final checksum；"合并后校验→重试 3 次→删文件禁源重下"流程落到 SWDM 段拼接后；持久化续存方向 SWDM 已领先（ResumeStore 雏形），避开清缓存设计。
- **DL-2**：四层结构（API 梯度→源级熔断→单退化→任务级阈值）整体移植；自适应超时替代固定 30s 段超时；慢速掐死作重试判定；429 特例（sleep 值须实测）。
- **DL-3**：动态分裂/全局配额 vs 静态 8 段+槽 2 路线选择（实测对比）；30 点滑窗替代单 EMA；自适应速度下限须加衰减。
- **DL-4**：PCL2 "<1MB 不分割"直接印证 SWDM minSeg=1MB 既有方向；单流+进度桥接即可。
- **DL-5**：NetFile.Tasks 反向引用是同构物；PendingCount 修正↔Interlocked+回滚口径。
- **DL-6**：State setter 双通道=正解（DownloadScheduler 转移点同步总线报状态）；300ms 节流+脏检查+页面不可见不刷新作 UI 兜底。
- **DL-7**：错误聚合四步+处置建议+单击复制。
- **DL-8/DL-9**：无直接 PCL2 输入（文档一致性/temp 注入化为域内事）。

## 6. 不可移植/不照抄清单（纪律性标注）

1. 原生 Thread 体系（SWDM 用 Task/Channel，线程模型不同层）；2. 新任务清空 Download 缓存目录（跨次续传必丢）；3. 自适应速度下限只增不减（须加衰减）；4. 64 线程默认（对 Steam CDN 过激+429 高危）；5. 域名硬编码禁多线程清单（SWDM 应以 RouteToFallback 语义替代黑名单）；6. BMCLAPI 特例与 100ms 节流（SWDM 无此源）；7. 自更新 OSS 桩化（对照 Velopack）；8. 伪造进度曲线：与"字段来源诚实标注"存在张力，2.1 落地须讨论组裁决（建议显示层仿真+快照保真分离）。

## 7. 交叉引用

- dl-kernel.md：IDM 差距 G1~G8 定义见 §7.3；DL-1~DL-9 见 §8；ResumeAsync 契约见 §3.4。本文件为其 PCL2 实现参考附件。
- research 域 `docs/research2/notes/digest_2026-10-08_PCL2_source.md`：资讯生态（PageLaunchRight 远程 XAML：版本端点探测→双键缓存→两道哈希门→黑名单预扫+XamlReader.Load）、IA（PageSubType 对象作用域+M2 反面教材→SWDM 必须 GameId 参数化）、mod 库目录时间戳+双源指纹——**视角互补，引用以本文件+research.md §2.7 校对口径为准**。
- 两域 PCL2 研究一致点：OSS 克隆自更新桩化、mod 更新双源指纹+缓存体系、无用户暂停/优先级。（两份原始 subagent 报告为行级证据来源，已归档于 leader 会话。）
