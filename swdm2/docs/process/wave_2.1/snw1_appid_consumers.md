# SN-W1 · WorkshopItem.AppId nullable 化消费链对账清单（条件①）

- **触发**：core 转观察项 `SteamWebApiClient.cs:255 new AppId(0)` 兜底=CreatorAppId 缺省即抛 ArgumentException（既有风险）；core-lead 承担 WorkshopItem.AppId nullable 第一刀（bug 归属制，WorkshopItem.cs:13 属 core；同文件 :22 `ulong? FileSize` 已有 nullable 先例）。
- **三条件**：①蒸汽域出消费链对账清单（本文件）；②立项归 SN-W1 波次（下波，本波不受影响）；③验收门=全量回归（Core+Steam+Ui)+计数 bump+Nullable 语义契约测。
- **现状基线（grep 2026-10-10 22:3x)**:WorkshopItem.AppId 消费点比分预测小，集中在 App 域 3 文件 + Downloads 域 1 文件 + core 自身。

## 1. WorkshopItem 构造点（全树 5 处，tests 零构造点）

| # | 位置（file:line) | appId 来源 | nullable 化后处理 |
|---|---|---|---|
| C1 | `swdm2/src/Swdm2.Steam/Web/SteamWebApiClient.cs:253-255`（MapToWorkshopItem) | `d.CreatorAppId.HasValue ? new AppId(d.CreatorAppId.Value) : new AppId(0)` | **SN-W1 主注入点**：改 `d.CreatorAppId.HasValue ? new AppId(d.CreatorAppId.Value) : null`（债务本源消除，0 哨兵删除） |
| C2 | `swdm2/src/Swdm2.Steam/Community/CommunityPageSource.cs:119` | `appId` 外部参数（browse 路径，由调用方传入；筛选上下文=当前查询的 app，非条目字段） | 评估：browse 语义=appId 为查询条件而非条目数据，应保持**非空构造**（调用方必传）；若调用方可能传 null 需调用侧一并收口 |
| C3 | `swdm2/src/Swdm2.Steam/Community/CommunityPageSource.cs:139` | 同上（detail 路径） | 同 C2 |
| C4 | `swdm2/src/Swdm2.App/ViewModels/MainShellViewModel.cs:124-127` | `item.AppId ?? new AppId(550)`（**item=WorkshopBrowseItem，其 AppId 已是 AppId?**——browse 源已有 null 兜底=550 哨兵） | 已有 null 处理；构造 WorkshopItem 传 `app` 非空。550 哨兵语义=core 关切的"哨兵坏味道"同族，SN-W1 波次评估是否显式化（本点不阻断） |
| C5 | `swdm2/src/Swdm2.App/ViewModels/ModDetailPageViewModel.cs:410-412` | `Item?.AppId ?? new AppId(4000)`（Item=WorkshopItem?,?传播+兜底） | nullable 化后 `Item?.AppId` 类型 AppId?→`?? new AppId(4000)` 行为不变（Item null 或 AppId null 均落 4000)。4000 哨兵同族评估 |

## 2. WorkshopItem.AppId 读取点（真消费链）

| # | 位置（file:line) | 用法 | nullable 化后处理 |
|---|---|---|---|
| R1 | `swdm2/src/Swdm2.App/ViewModels/LibraryPageViewModel.cs:201` | `candidate.RemoteItem.AppId.Value.ToString(InvariantCulture)` → 下载目标目录路径拼接 | **变 null 即路径无意义**：改 `RemoteItem.AppId?.Value.ToString(InvariantCulture) ?? string.Empty` 或跳过该 candidate（更新候选=RemoteItem 非空语义保证，见下"语义判定"） |
| R2 | `swdm2/src/Swdm2.App/ViewModels/LibraryPageViewModel.cs:206` | `new DownloadTask(..., candidate.RemoteItem.AppId, dest)` | Downloads 域 ctor 第三参（**DownloadTask.AppId 类型待 dl-kernel 确认=AppId 还是 AppId?**);若非空需 R1+R2 同步空处理（跳过 candidate 或 DownloadTask.AppId 亦 nullable 化=跨第三域） |
| R3 | `swdm2/src/Swdm2.App/ViewModels/ModDetailPageViewModel.cs:410` | 见 C5 | 见 C5 |
| R4 | `swdm2/src/Swdm2.Core/Domain/WorkshopItem.cs:54` | `Equals` 结构性比较 `AppId == other.AppId` | core 承担（== 对 AppId? 语义变化，null==null=true 需契约测覆盖） |
| R5 | `swdm2/src/Swdm2.Core/Domain/WorkshopItem.cs:69` | `GetHashCode` `hash.Add(AppId)` | core 承担（null 哈希合法，HashCode.Add(null) OK） |

## 3. 相关下游（非 WorkshopItem.AppId 但同簇，判定归属）

- `Downloads` 域：`DownloadTask` ctor 第三参（R2 消费）+`SteamCmdProvider.cs:116 App: task.AppId`+`SteamKitCdnProvider.cs:65 task.AppId`+`DownloadTaskRowViewModel.cs:105 AppId = task.AppId` —— 全随 R2 的 DownloadTask.AppId 类型决定，**归属 dl-kernel 确认**。
- `MainShellViewModel.cs:230`、`SphereHomePageViewModel.cs:109/117/122/132`、`SettingsPageViewModel.cs:203`、`DefaultGameService.cs:44-62` = BoundGame/DefaultGame 的 AppId(int 或 AppId 类型）= 游戏选择域，**不消费 WorkshopItem.AppId**，不受影响。
- `NewsClient.cs:241/272/305/327` query.AppId=NewsQuery 域，不受影响。

## 4. 语义判定建议（蒸汽域立场）

- **R1/R2 的 candidate.RemoteItem**（更新候选=库内条目对比远端详情产生）：RemoteItem 来自 SteamWebApiClient 详情映射（C1 注入）。nullable 化后最稳健=**更新候选阶段跳过 AppId 缺省条目**（语义=无所属游戏的物品无法入下载队列，路径拼接无意义），而非用空 AppId 继续。
- **C2/C3 的 appId 参数**：保持非空（查询条件语义），若上层可能传 null 需在调用链收口（上层=App 域 browse VM，sysfeat 侧）。
- **哨兵 550/4000**：C4/C5 已有兜底逻辑行为正确；SN-W1 波次可选"显式 unknown 处理"（如显示"未知游戏"而非拼 CDN 链接），属体验优化非正确性——**不阻塞 nullable 化**。

## 5. 改动清单（SN-W1 波次执行用）

1. core(WorkshopItem.cs:13 AppId→AppId?,:37 ctor 参数 AppId?,:54/:69 比较哈希+契约测）——core-lead 承担。
2. 蒸汽域：`SteamWebApiClient.cs:255` 传 null（C1，一行）；`LibraryPageViewModel.cs:201/206` 空处理（R1/R2，App 域=需 sysfeat 配合或我域越界申请，**按域边界归 sysfeat**)。
3. Downloads:DownloadTask.AppId 类型对账=**待 dl-kernel 回复**。
4. 验收门=Core+Steam+Ui 全量回归+计数 bump+Nullable 语义契约测（WorkshopItem AppId null 相等性/哈希/构造合法）。

## 6. 未决项

- DownloadTask ctor 第三参类型（dl-kernel 确认中）
- C2/C3 上层调用链是否保证 appId 非空（sysfeat 侧 browse VM 路径）
- 契约测归属（core 测 WorkshopItem 语义；蒸汽域测 SteamWebApiClient null 传播；sysfeat 测 R1/R2 空处理）
