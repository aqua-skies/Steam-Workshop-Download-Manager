# SN-9 设计评审意见（steamnet-lead-v2）

- 日期：2026-10-10 凌晨
- 结论：**有条件通过**——六项关键决策全部 accept，但须先修订 4 处实质问题再进入实现
- 核验方式：core 源码抽查 + 限流双探证据（`itad_ratelimit_02/03.txt`）+ 用户裁决逐条对照

## 1. 真源核验结果（leader 亲查，全部通过）

| 设计断言 | 核验 |
|---|---|
| `PriceVerification`/`PriceConfidence` 全 src 零命中 | ✅ `grep PriceVerification|PriceConfidence` swdm2/src = 0 匹配 |
| `PriceSnapshot` 主构 `(PriceSource, DateTimeOffset, bool isAuthoritative)` | ✅ `PriceSnapshot.cs:80`（record 声明在 :27）；`FetchedAt` Offset==Zero 强制在 :50-57；`ModelName` 仅 LLM 可携带守卫 :71-77；`IsAuthoritative` 注释契约 :59-64 |
| `Money` 非负守卫 + 3 位 ISO4217 + 不变量文化 | ✅ `Money.cs:15-31,41`（ctor 在 :34，record 在 :10） |
| `PriceSource {Itad,LLM,Unknown}` | ✅ `PriceSource.cs:8-18` |
| `IAsyncCache.GetOrAddAsync(key,factory,ttl,ct)→Task<TValue?>`，TTL 逐调用、深拷贝出口、single-flight、工厂异常不缓存 | ✅ `IAsyncCache.cs:9-23`，约束 `TValue:class, TKey:notnull` |
| `Throttler`=最小间隔模式不防窗口总量 | ✅ `Throttler.cs:72,86,97`（bucket→interval 字典 + AcquireAsync 串行等待） |
| t68 双源合并模式 | ✅ `ModDetailPageViewModel.cs:232`（`$"详情加载失败：API {apiResult.Error}；社区回退 {communityResult.Error}"`），同文件 :237-240 即字段来源标注范式 |

## 2. 六项决策裁定

1. **core DTO 差异→IsAuthoritative 落地：accept**。任务书/§2.4.3 草案的 `PriceVerification/PriceConfidence` 确不存在，core 用 bool 表达"ITAD=确定/LLM=不确定"正是用户裁决"LLM 永不出 Verified"的类型层落地。**不请求 core 域扩枚举**（bool 已足，强类型枚举为 gui 呈现便利引入 core 依赖不划算）；`StalePendingRecheck` 落子域缓存层是正确分层。`steamnet_v2_report_01.md` 中"消费 PriceVerification/Confidence"字样为笔误，由 leader 另行修订。
2. **限流 60 发/5min：accept**（双探证据：首 429 第 137 次 ra=203s / 第 100 次 ra=199s，天花板≈100/窗口）。
3. **裁决序 ①-④：accept**（与任务书 §2.4.3、ToS 三/④一致）。
4. **三空位零预置 + ApiKey 只走 ICredentialStore：accept**（用户裁决原样）。
5. **缓存分档（现价 10min/史低 24h/LLM ≤1h/uuid 7 天）：accept**，初值随使用标定。
6. **无 ITAD 基准时跳过离群判定、保留 IsAuthoritative=false：accept**——离群规则前提是存在基准；唯一来源时防线=IsAuthoritative=false+"不确定·仅参考"呈现（呈现契约归 gui，经 captain 对账）。

## 3. 须修订的实质问题（修订后即可实现）

- **R-A（IAsyncCache 失败信道）**：core 工厂签名 `Func<CancellationToken, Task<TValue>>`（TValue:class）**不承载 Result**——"失败结果不缓存"只能经"工厂抛异常→core 传播且不缓存"实现。§7 需写明：`IPriceCache` 包装层在 core 工厂内部把渠道错误映射为异常抛出、出口再转回 `Result<_,PriceError>`（或仅 successes 进 core 缓存、错误在包装层短路）。
- **R-B（stale 旁路状态）**：core 缓存过期即视为未命中（无 peek），`TryGetStaleAsync` 返回旧值需子域自持 `ConcurrentDictionary<string,(PriceSnapshot,过期点)>` 旁路状态；§7.3 需明确该状态归属与清理（非"包 core"一句话可了）。
- **R-C（币种回退载体）**：CN→CNY 失败回退 US 时，"显式标注币种来源"要有载体：`ItadPriceContext` 增加有效 country/currency + 回退标记字段（否则 DEV_PLAN §5"字段来源标注可测"的验收点无法满足，缺标注=failure）。
- **R-D（限流余量算术）**：§8"距实测天花板 ≥2.5×"表述不准：60 vs 100/窗口 = 1.67×（窗口按 300s 计）；若窗口实为 200s 则服务端 5min 等效容许≈150，余量≈2.5×。改为"余量 1.67×–2.5×（窗口实长 200-300s 未定，随真实使用标定）"。

## 4. 实现期补充约束

- 熔断 bucket=`itad` 须走现有 `ResiliencePipeline`/`ICircuitBreaker` 驱动范式（`Throttler.cs:134,209`），先核验 `ICircuitBreaker` 成员表再接线，403/key 类业务失败不计熔断。
- `PriceError.None` 建议删除（成功只走 `Result.Ok`，保留 None 是误用脚枪）。
- 行引用勘误：`PriceSnapshot` 主构在 `:80`（非 :27）、`Money` ctor 在 `:34`（非 :10）。
- 装配依赖（sysfeat，经 captain，不阻塞本子域编码）：AppHost 需为 ITAD/LLM 提供裸 `HttpClient` 出口（不复用 SteamHttpHeaders 指纹头）；两渠道 key 持久化 + 设置页两入口。测试可直接构造客户端，不经 AppHost。

## 5. 下一步

sn-prices-dev 修订 §4 四条后开始实现 `Prices/` 子域代码+测试（≈60 测，`[Theory]+InlineData`，Steam 174→~234 不回归）；硬时间点：每个文件编辑后 build 0-0（串行锁 XD5，cmd /c 重定向，TMP 工作区化）。sn-news（SN-7）与 sn-workshop（SN-3→SN-1/2→SN-13）产出待评审。
