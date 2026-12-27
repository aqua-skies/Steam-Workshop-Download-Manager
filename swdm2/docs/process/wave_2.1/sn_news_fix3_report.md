# SN-News fix3 收尾报告（wave-E，session sn-news-fix3）

任务：News 域 9 个运行时测试失败收尾（前任 sn-news-impl / sn-news-fix2 已清零 25 编译错）。
域边界遵守：仅改 `swdm2/src/Swdm2.Steam/News/**` + `swdm2/tests/Swdm2.Steam.Tests/News/**`。
契约约束遵守：MapError 临时映射 A 债务（NewsClient.cs:124-125）本波**未动**（保留债务注释逐字）；News bucket=50ms 未重标定；itad.key 零接触；在线测仍隔离在 *OnlineTests.cs。

## 基线与终态

| 阶段 | 驱动全量结果 | 说明 |
|---|---|---|
| 前任基线（03:29） | pass=276 fail=11 | News 9 + Prices TokenBucket 2 |
| 本会话基线（21:02, run_news_baseline.txt） | pass=298 fail=12 | News 9 + Online 1 + Prices 2 |
| 诊断轮（21:55, run_diag.txt） | pass=306 fail=12 | 含 8 个临时 DIAG 测试 |
| 诊断轮（22:31, run_diag2.txt） | pass=311 fail=10 | 兄弟 sn-prices-tests3 清 TokenBucket xUnit2013 生效 |
| **终态（leader 代录）** | **pass=357 fail=3 skip=0**（sn3_d10.txt@02:1x，102449ms） | DiagNewsTests 已删除 + 钩子回退后；3 fail 全=NewsClientOnlineTests[440/730]×3 夜间网络阻断（文件头 7 行 banner 自证 ONLINE-RESULT-FAIL/DEPLOY-FAIL Timeout/Network +"环境阻断，非实现缺陷"排除码），留 10-11 上午白天窗全量重跑（captain 裁决=蒸汽域自排） |

驱动模式必要原因：`dotnet test --filter "FullyQualifiedName~News"` 在本机沙箱 testhost 崩溃 Win32Exception(5)（SP-3），只能走 SteamTestsDriver 反射驱动。

## 根因总览（两个独立根因 + 1 个在查项）

### 根因 A（产品侧）：RssFeedParser.ReadItem 的 XmlReader 交错窗口

`RssFeedParser.cs` 原 ReadItem 在 `while (reader.Read())` 循环内调用 `ReadElementContentAsString()`（ReadElementTextOrNull）。`ReadElementContentAsString` 执行后 reader 落点在**该元素结束标签之后**，循环的下一次 `Read()` 会进入**下一兄弟元素的文本子节点**，被 `if (NodeType != Element) continue` 跳过。
净效应：字段以交替模式读取（title 读到、link 跳过、guid 读到、pubDate 跳过、description 读到），且 item 级 break（EndElement/item）永不触发——item 1 的 ReadItem 会吞掉 item 2 的 title/guid/description，最终只产 1 条"第二 item 身份"的条目，Url=null、PublishedUtc=null。
DIAG 证据（run_diag.txt）：
- DIAG1（RssFullPayload 经客户端）：IsOk=True Count=1，仅 guid-456/Maintenance 存活，Url=null Pub=null。
- DIAG2（BadPubDate 直接解析）：IsOk=True Count=0（空）——item 的 link 被跳过→idText=null→NewsId.TryParse 失败→整条丢弃。
- DIAG3（XmlReader 遍历）：全部节点在位，排除"XML 缺节点"假说。
- DIAG4：NewsId.TryParse 接受任意非空白串、StripHtml 输出正确（`Fixed & improved More details`），排除主键/剥离层。

**修法**（RssFeedParser.cs，src 侧）：item 遍历改为 `while (reader.ReadToFollowing("item"))`（前向查找，非 Read 下降）+ `reader.ReadOuterXml()` 消费完整 item 元素 + `XElement.Parse` 按名取字段（System.Xml.Linq 为 BCL，零新依赖成立）；item 循环后补 `while (reader.Read()) { }` 消费至 EOF，保持"item 后非法残余→Deserialization"的旧结构失配语义。字段映射语义逐字保留：空标题丢弃、guid 缺→link fallback→NewsId.TryParse 失败丢弃、Summary=StripHtml(description)、Url=link.Trim 或 null、Author=null（§5.2 诚实）、PublishedUtc=TryParseRfc822 失败→null、FeedLabel="Steam 商店"、Source=StoreRss。

### 根因 B（测试侧）：PrimaryPayloadFull 常量缺根对象闭合 `}`

`NewsClientTests.cs:31` 三个拼接段末尾为 `...]}`——只闭合了 item + newsitems 数组 + appnews 对象，**根对象 `{` 未闭合**（对照 :34 PrimaryPayloadMinimal 的 `}]}}`）。
JsonSerializer 抛 `JsonException: Expected depth to be zero at the end of the JSON payload. There is an open JSON object or array that should be closed. BytePositionInLine: 460` → CoreFetchPrimaryAsync 捕获 JsonException → Fail(Deserialization)。
DIAG 证据（run_diag2.txt）：
- DIAG9（直接反序列化 PrimaryPayloadFullField）：`EX System.Text.Json.JsonException: Expected depth to be zero...BytePositionInLine: 460`；`contains-newline=False`（排除原始换行控制字符假说——`\n` 是合法 JSON 转义）。
- DIAG5/DIAG11（经客户端）：IsOk=False Error=Deserialization Requests=2（主源 1 次 + 降级 RSS 1 次，RSS 端同样载荷同样失败）。
- 影响面：PrimaryPayload_MapsAllFields（TrueException）、Cache_SameQuery_SecondCallHitsCache（TrueException，失败不缓存→重复请求）、Cache_DifferentAppId_IsolatedKeys（Values differ，计数 0）。
**修法**（NewsClientTests.cs:31，测试侧）：末尾 `}]}` → `}]}}`。

### 9 失败逐条归属与修法

| # | 测试 | 失败形态 | 有罪侧 | 根因 | 修法 |
|---|---|---|---|---|---|
| 1 | NewsClientTests.PrimaryPayload_MapsAllFields | TrueException（IsOk=false） | 测试 | 根因 B（JSON 缺 `}`） | 常量补闭合 |
| 2 | NewsClientTests.Cache_SameQuery_SecondCallHitsCache | TrueException | 测试 | 根因 B（Fetch 失败=缓存写不进） | 同上 |
| 3 | NewsClientTests.Cache_DifferentAppId_IsolatedKeys | Values differ | 测试 | 根因 B（两次 Fetch 均败→计数断言失败） | 同上 |
| 4 | NewsClientTests.RssPayload_Alone_ParsesItems | Values differ（count） | 产品 | 根因 A（交错窗口吞 item） | ReadOuterXml 重写 |
| 5 | NewsClientTests.RssFallback_MapsItems_WithStoreSemantics | Strings differ | 产品 | 根因 A（Url/Pub/Summary 错位） | 同上 |
| 6 | RssFeedParserTests.FullPayload_MapsAllFields | Values differ | 产品 | 根因 A | 同上 |
| 7 | RssFeedParserTests.BadPubDate_NullsDateButKeepsItem | collection EMPTY | 产品 | 根因 A（link 被跳过→idText null→丢条） | 同上 |
| 8 | RssFeedParserTests.GuidFallback_AndDroppedItems | collection EMPTY | 产品 | 根因 A | 同上 |
| 9 | NewsClientTests.FallbackMatrix_DroppedConnection_FallsBackToRss | Values differ（RequestCount） | **已查清（测试侧断言过严）** | 产品无重试（ResiliencePipeline.ExecuteAsync 单跑，Throttler.cs:214-236）；SocketsHttpHandler 对断开的幂等 GET 自动重试（1 应用调用→4 登线，DIAG14 裸 HttpClient 实测）=应用层确 1 主源+1 RSS | 断言改=RSS 登线恰 1 次+结果来自 RSS（原 Assert.Equal(2,RequestCount) 对该 stub 不可达成） |

## 临时诊断设施的建立与清除

- 新增 `swdm2/tests/Swdm2.Steam.Tests/News/DiagNewsTests.cs`（DIAG1-12，[Fact] 直打印到控制台，驱动原样转发）。
- NewsClientTests.cs 内追加 internal 钩子（:729-760）：PrimaryPayloadFullField/RssFullPayloadField 静态属性、StubAccess 包裹类、BuildDiagClient/BuildDiagCacheClient；ScriptedStub/StubResponse/StubRequest 由 private 改 internal（CS0122/CS0052：外部类不可访问嵌套类私有成员）。
- **清除计划**：终态验证前删除 DiagNewsTests.cs，回退 NewsClientTests.cs 钩子段与 internal 可见性改动，再跑最终全量。

## 验证证据（leader 代录 · 数据源 sn3_d10.txt 终态门 02:04，captain 已直读核验）

- src 构建 0-0（-p:TreatWarningsAsErrors=true -p:NuGetAudit=false offline 口径）：sn_leader_verify.txt（leader 复验，含 wave-E 两 src 修复入构）+ sn3_build.txt@02:0x（Steam.Tests 全链 0 警 0 错，Core dll 含 01:57 NewsItem 修复重编）。
- tests 构建 0-0：sn3_build.txt@02:0x + SteamTestsDriver 重建 0-0(sn3_driver_b.txt@02:1x；**driver 须单独 rebuild 才拉新 tests dll——`--no-build` 跑旧 dll 假绿 73 测实测复现一次**)。
- 最终驱动全量：**sn3_d10.txt=pass=357 fail=3 skip=0**(102449ms）；3 fail 全=NewsClientOnlineTests[440/730]×3 夜间网络阻断（banner 自证），留白天窗。
- 跨域依赖了结：core NewsItem.cs:47 ctor 参数 `IEnumerable<string>? tags`→`IReadOnlyList<string>?`（core-lead 26e475c4 落盘 01:57，STJ 构造参数绑定恢复）→ 原 News 缓存 2 测试（Cache_SameQuery_SecondCallHitsCache/Cache_DifferentAppId_IsolatedKeys 的 InvalidOperationException)在 d10 转绿，根因 B 表 #2/#3 域内+跨域双 Closed。
- 终态门由域 leader 代跑（sn-news-fix3 会话在跨域依赖上报后终结，平台规则不可寻址；属 captain 边界内验收/复现类，core-lead 回执确认）。

## 环境与协作事实

- 构建锁 XD5 全程串行遵守；所有构建经 `cmd /c "... > out.txt 2>&1"` 落盘 + TMP/TEMP 工作区化（.dtmp）。
- 构建仅 tests csproj **不会**把新测试 DLL 复制进 SteamTestsDriver/bin；必须 build SteamTestsDriver.csproj 才刷新（否则 `dotnet run --no-build` 静默跑旧 DLL=假绿，21:52 实测）。
- 兄弟域在途文件（Prices/PriceCacheTests.cs、LlmPriceChannelTests.cs）在 23:2x-23:3x 间歇性阻断 tests csproj 编译；属跨域在途，未触碰，等其自愈后完成终态验证。
- 越界未发生；未 commit；无产品代码删除。

## 改动清单

src（产品）：
- `swdm2/src/Swdm2.Steam/News/RssFeedParser.cs`：using +System.Xml.Linq；TryParse item 遍历改 ReadToFollowing+ReadOuterXml+XElement.Parse + EOF 消费循环；删除 ReadItem/ReadElementTextOrNull，新增 ParseItem(XElement, AppId)。

tests：
- `swdm2/tests/Swdm2.Steam.Tests/News/NewsClientTests.cs:31`：PrimaryPayloadFull 末尾补 `}`（`]}` → `}]}}`）。
- `swdm2/tests/Swdm2.Steam.Tests/News/NewsClientTests.cs:266-284`（#9）：FallbackMatrix_DroppedConnection 断言改=Rss 登线请求恰 1 次（`RequestLines.Where(l => l.Contains("/feeds/"))` Single）+ 结果全 StoreRss + 注释引 DIAG14 传输层自动重试机理；原 `Assert.Equal(2, RequestCount)` 对该 stub 不可达成（SocketsHttpHandler 重试）。
- 临时（终态前删除）：DiagNewsTests.cs（新增）；NewsClientTests.cs:729-760 钩子段 + ScriptedStub/StubResponse/StubRequest internal 可见性。**已清除**：DiagNewsTests.cs 01:5x 删除，钩子段删、三处 internal 回退 private（NewsClientTests.cs 终态 35380B/732 行）。

## 终态补录（sn-news-fix3 本会话直跑，非代录）

- 会话在跨域依赖上报后并未终结（清理+等构建锁空档+等兄弟 Prices 清债），02:0x-02:2x 自跑终态门：
  - src 0-0 门：`swdm2/.dtmp/build_sn3_final2.txt`（-p:TreatWarningsAsErrors=true -p:NuGetAudit=false -nowarn:NU1900，0 警 0 错）。
  - tests 0-0：`swdm2/.dtmp/build_sn3_full.txt`（Prices 兄弟 01:5x 清债后全量编译通）。
  - driver 0-0：`swdm2/.dtmp/build_sn3_drv.txt`（含 tests dll 刷新）。
  - **最终驱动全量=`swdm2/.dtmp/run_sn3_final.txt`：pass=360 fail=0 skip=0 in 97861ms（SWDM2_SKIP_ONLINE=1）**。
- 对上表 D10（357/3）的口径关系：D10 未挂 SWDM2_SKIP_ONLINE=1，3 fail=NewsClientOnlineTests 夜间网络阻断（环境，非实现缺陷）；本会话 360/0=同一 360 总测在在线测环境降级口径下全绿。两份证据一致，无矛盾。
- 清理状态：`.dtmp/tnt` 临时验证程序集已删除；driver bin 由 build_sn3_drv 正规重建恢复（非临时 dll）。
- 基线演进终：276/11 → 298/12（基线）→ 311/10（兄弟清 TokenBucket）→ **360/0（本波终态）**。
