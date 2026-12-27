# SN-7 设计评审（steamnet-lead-v2 亲审）

**结论：有条件通过。** 设计文档 `sn07_design.md`（226 行）六要素完整、降级矩阵周密、与 core C1 契约对齐已核真。评审人逐条抽查了承重源码断言（见下"真源核验"），全部属实。开工前须落实 ③④ 两条修订与 5 条补充约束，其余按设计执行。

## 真源核验（leader 亲查，全部通过）

- `NewsError.cs:8-39`：10 成员枚举，**无 CircuitOpen**；类注释 :4-7 明文"不复用 SteamError，避免跨域语义耦合；新闻两通道零账号零 key 故无 AuthRequired；失败传播一律走 `Result<T,NewsError>`"。→ 裁决项①成立：契约错误类型用 NewsError 是唯一自洽选择（core 真源）。
- `Throttler.cs:51-64` ThrottleBuckets 现有 4 桶：CommunityDetail/CommunityBrowse/Api/Store——**无 "news" 桶**；`:78-84` DefaultIntervals 四条；`:90` ctor `intervals=null`→默认表，`:94` 赋值；`:97-106` AcquireAsync=GetOrAdd(bucket→interval)，**未知桶 TryGetValue 落空=TimeSpan.Zero（绕节流风险属实）**。
- `Throttler.cs:209-231` ResiliencePipeline：breaker 开态两次检查 `Fail(SteamError.CircuitOpen)`（:217-223）；结果后 `RecordSuccess/RecordFailure`（:225-229），**任何 Fail 都计熔断**。
- `SteamError.cs:7-50`：SteamError 有 CircuitOpen(:31)，注释明文"UI 据此区分网络不通与主动熔断"——**设计把"熔断文案区分"丢掉是回退，裁决项④应选 B**（见下）。
- `AppHost.cs:116`：`_throttler = new Throttler(SystemTimeProvider.Instance)`——用默认表（无显式 intervals 注入）。→ 设计 §3.3 "AppHost 显式注入间隔表"假设不成立；补 `["news"]=50ms` 到 DefaultIntervals 即让默认表覆盖。
- `AppHost.cs:153-158` / `MainShellViewModel.cs:206-213,232`：装配核验见 sn03_evidence.md（四客户端缺口已消除；:232 browse 源残留缺口=SN-13 收紧时同步修，跨 sysfeat）。

## 裁决项处置（设计 §9 七项）

1. **SteamError→NewsError 笔误**：确认。契约=Future `Result<IReadOnlyList<NewsItem>,NewsError>` FetchAsync(query,ct)，与 core C1 一致。sysfeat S3.2 消费侧需对齐（转 captain）。
2. **Empty 不降级（空是确定性答案）**：accept。补充约束见 R-E。
3. **跨域 ThrottleBuckets.News 常量缺失**：设计识为跨域，实际 **Resilience 在本域边界内**（swdm2/src/Swdm2.Steam/Resilience/）。修订：本任务内直接补常量+默认表（见 R-F），跨域部分降为"通知 sysfeat 装配侧"，不再依赖 sysfeat 才能开工。
4. **NewsError 缺 CircuitOpen 值**：选 **B（core 补值）**，理由=SteamError.cs:31 注释明文 CircuitOpen 的存在意义就是 UI 区分"网络不通 vs 主动熔断"；映射进 RateLimited 会丢该区分，且 news 双桶独立 breaker 的开态需要显式表达。core C1-C3 已交付且 NewsError 鲜有消费方，加值风险低。**转 captain 向 core 域提对账**；core 拒绝时退守 A（映射 RateLimited）并在代码注明债务。
5. **TTL 10min**：accept（类比现有 browse 缓存 60s~10min 量级+新闻免费源；SN-8 复测后可调）。
6. **body-read 10s**：accept 候选初值（前任实测单发可挂 85 分钟；10s 与 20s overall 超时的层属关系设计已论证）。
7. **maxlength=300 固定**：accept（解析非截断；长文摘要截断在消费侧）。

## 实质修订（R-*）

- **R-E（Empty 与熔断计数）**：ResiliencePipeline.cs:225-229 对任何 Fail 都 RecordFailure。**Empty 等非错误语义的 Fail 不得经 ResiliencePipeline 传播**——否则空结果会计入熔断阈值。修订：RSS/主源"空载荷"判定在 pipeline **外**完成（action 返 Ok(条目列表)，含空列表；外层判空→Ok(空)），或映射为 Deserialization 之外路径前先剥离。守护测试：连续 N 次 Empty 出现后 breaker 不开。
- **R-F（news 桶落表）**：`ThrottleBuckets` 加 `News` 常量 + `DefaultIntervals["news"]=50ms`（SN-8 实测标定值）。AcquireAsync 未知桶=Zero 的旁路由此关闭。sysfeat 装配侧（AppHost.cs:116 new Throttler）**无需改动**（默认表已含）；仅通知。
- **R-G（breaker 初始化）**：AppHost 现有 SharedCircuitBreaker 单实例多桶共享计数（Throttler.cs:134 CircuitBreaker.IsOpen(bucket)）。设计要"双 breaker 独立实例"——落装配时由 sysfeat 构造两个独立实例或本域在 NewsClient 内自持两个 ICircuitBreaker 字段。**实现期不得复用 SharedCircuitBreaker 单例**（否则跨域计数污染，违背设计初衷）。
- **R-H（MapError 落点）**：CircuitOpen→NewsError.CircuitOpen 映射（选项 B 成立后）；core 域补值落定前的临时映射=A，注明 `// 债务：core 补 NewsError.CircuitOpen 后改回`。
- **R-I（NewsBucket 空响应）**：Empty 判定前置守卫：RSS 与主源解析出的 0 条均归 Ok(空)，降级矩阵 §"不降级"行维持。

## 补充约束

- 不复用 SteamHttpHeaders 指纹头（ITAD/LLM 同等待遇的裸 HttpClient 出口属 sysfeat 装配侧；如需对账转 captain，不阻塞本任务编码）。
- 测试全 [Theory]+InlineData，禁 MemberData/ClassData；新增 ≈ 离线 ScriptedStub 同构族；Steam 174 不回归为底线。
- 实现前复跑 sn03_evidence 结论核对装配侧未变。

## 下一步

- ③④ 转 captain：③ 知会（本域已自决落表）；④ 正式向 core 域提"NewsError 加 CircuitOpen"对账。
- 本评审落盘后派实现 subagent（sn-news-impl）：先补 R-E/R-F/R-G 到 sn07_design.md，再写 3 产品文件+测试。
