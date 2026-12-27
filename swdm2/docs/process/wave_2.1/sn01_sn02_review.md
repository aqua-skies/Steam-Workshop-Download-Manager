# SN-1 + SN-2 方案评审（steamnet-lead-v2 亲审）

**结论：批准开工。** 方案三步骤（提取纯函数 / SortKey 参数化映射 / 默认值对齐）方向正确、影响面已自查、降级策略与既有模式一致。leader 亲查了全部承重源码断言，均属实（真源核验记录见 wave_2.1 交接账本）。以下补充约束在实现时落实。

## 真源核验（leader 亲查，全部通过）

- `CommunityWorkshopBrowseSource.cs:112-115`：CoreFetchAsync 硬编码 actualsort/sort/browsesort=totaluniquesubscribers，无 SortKey 映射——属实。
- ParseEntries :159-189：条目 Subscribers/UpdatedAt 恒 null，:184-185 已诚实标注——属实。
- ctor :52-66 throttler/breaker 可选；FetchAsync :77 走 ResiliencePipeline(bucket=CommunityBrowse)；CachedFetchAsync :82-98 缓存工厂失败抛 WorkshopSourceException——属实。
- `WorkshopBrowseQuery.cs:19` 默认 SortKey=Title；:31-38 枚举三分量；:25-27 CacheKey 全字段指纹——属实。
- `StoreSearchWorkshopBrowseSource.cs:167-187` ApplySortAndPage 模式=Title 客户端排序/其他键 LastSortDegraded 诚实降级保持端点序（:182 设值）——属实，本方案 Community 侧降级沿用此模式。
- `WorkshopBrowsePageViewModel.cs:197-201`：生产唯一 WorkshopBrowseQuery 构造点显式传 SortKey=UpdatedAt+desc；:390-419 客户端 switch 重排——**默认值改动不波及生产路径**，属实。
- `grep new WorkshopBrowseQuery` 全仓 21 处=生产 1（VM:197）+测试 20（Steam.Tests）——属实。旁证：StoreSearchWorkshopBrowseSourceTests.cs:194-200 用显式 SortKey 传值，:210-213 的 Non_Title 降级测=既有诚实降级模式。
- `CommunityBrowseSourceTests.cs`：77 行 4 测全 [Fact]（真实快照解析/去重/空 html）——属实，新增 [Theory]+InlineData 按 b11 裁决落 CommunityBrowseSourceTests。

## 补充约束（落实在实现里）

- **C1（URL 参数映射测试断言）**：BuildBrowseQueryString 提取为 `internal static`（同程序集测试可见），对三分量 SortKey 各写一条 InlineData：Subscribers→totaluniquesubscribers、UpdatedAt→mostrecent、Title→保持端点默认 totaluniquesubscribers 且**置 LastSortDegraded 标志**（同 StoreSearch :172-183 模式）。
- **C2（默认值变更回归保障）**：WorkshopBrowseQuery 默认改 Subscribers 后，grep 全部 21 处构造点逐一确认无隐式依赖 Title 默认值——已知 StoreSearch 测试多显式传值、生产 VM:197 显式传值。测试里凡**依赖默认值**的旧断言（若有断言排序的）需同步修或显式化。
- **C3（SortDescending 纯客户端重排不动）**：VM :390-419 已处理，Community 源不服务端化 desc 参数——方案已含，重申以免越界。
- **C4（numm 页大小不动）**：numm vs 1.x numperpage 存疑项不在本任务范围——同意方案处理（不动）。numm 页大小参数保留原样。
- **C5（测试纪律）**：新增测全 [Theory]+InlineData 禁 MemberData/ClassData；Title 降级测试须断言**端点序保持**（不造假），照 Non_Title_Sort_Key_Degrades_Honest(:206-216) 模式。
- **C6（构建纪律）**：串行锁 XD5；cmd /c 重定向 out.txt；TMP/TEMP 工作区化；每步编辑后 build 0-0（-warnaserror）；不 commit；驱动器禁 --no-build；CS0246/CS0433 幽灵缺类先 rmdir bin/obj。Steam 174→175 不回归为底线（新增 1 测）。
- **C7（域边界）**：本任务仅改 CommunityWorkshopBrowseSource.cs + WorkshopBrowseQuery.cs + CommunityBrowseSourceTests.cs。MainShellViewModel.cs:232 装配缺口**属 sysfeat 域禁碰**（已在 sn13 草案标注跨域同步，转 captain）；CommunityCommentSource 同理禁碰。
- **C8（自检循环）**：pwsh Start-Sleep 900-1200s run_in_background；唤醒首行声明"存活+一句话进度/卡点"后重挂 timer。
- **C9（诚实降级注释）**：Title 键无服务端键的降级须在代码注释+测试名表明（"端点默认序"非客户端排序），沿用 LastSortDegraded 命名。

## 跨域项转 captain（不经手不阻塞本任务）

1. MainShellViewModel.cs:232 browse 源装配缺口（S0.2 未覆盖）→ sysfeat 同步修一行（SN-13 前置门）。
2. SN-13 4 ctor 收紧后 MainShellViewModel.cs:208 已传齐免改，:232 一行同步改（与 1 合并）。
3. UiTests 7 处 ctor 调用同步补参数（我域 Steam.Tests 15 处自改）。
