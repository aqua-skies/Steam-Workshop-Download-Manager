# steamnet-lead-v2 上任回执 01 · 2026-10-10 01:4x

回执四条：①材料消化+自检循环；②subagent 任命名单；③头三条实活结果+时间表；④跨域对账清单。

## ① 材料消化确认 + 自检循环

已通读：上任书（wave_2.1/steamnet_v2_brief.md 69 行全文）、本域报告 steam-net.md（317 行全文）、DEV_PLAN_2.1.md（355 行全文）、core.md（243 行）、sysfeat.md（255 行）。消化要点自检通过：

- SN-1~16 任务表与优先级（SN-3>SN-1/2>SN-7/8>SN-9>其余）；
- 前任三阶段标定结果不复做：news bucket=50ms、breaker 候选={3,30s}、lookup 桥匿名 200、ITAD 直连可达；
- core C1/C2/C3 已交付为真源：SN-9 消费 core 的 `PriceSnapshot`/`Money`/`PriceSource`/`PriceVerification`/`PriceConfidence`，不沿用 steam-net §2.4.3 草案字段名；
- sysfeat S0.2 装配断链修复已完成 → SN-3 前置门解除，我域 SN-13 ctor 收紧可直接开工；
- sysfeat S3.2 期望我域契约：`INewsSource.FetchAsync(query,ct)→Result<IReadOnlyList<NewsItem>,SteamError>`，ISteamNews 主+RSS 降级。

自检循环：按用户规则 ②（实测修正路径）——后台 sleep job（pwsh Start-Sleep 1000s，run_in_background，job=pwsh-1），完成通知即唤醒→声明"存活+一句话进度/卡点"→重新挂 timer；禁 task_board_schedule 心跳。已在任。

## ② 头三条实活结果

key 纪律全程合规：仅从 `%LOCALAPPDATA%\SWDM\itad.key` 读 api_key，仅以 ITAD-API-Key 头发送，从不回显/落盘；探针脚本 swdm2/docs/process/wave_2.1/itad_probe_01.ps1 及输出 itad_probe_01.txt 已落盘（无任何明文 key）。

### 实活 ①（overview/v2 CN/US 币种对照）✅ 已决

真实 key POST /games/overview/v2，正确形态=**query 参数 `country` + body 裸 JSON 数组**（body={"gids":[...]} 对象会被 400 拒："Request body must be non-empty JSON array of game IDs"）。

| country | 状态 | 现价 | 史低 | 币种 |
|---|---|---|---|---|
| CN | 200 | amount=36（amountInt=3600，GreenManGaming id=36，cut=0） | amount=9（Steam id=61，cut=75%，2016-04-12） | **CNY** |
| US | 200 | amount=9.99（999） | amount=2.49（249，2012-11-02） | **USD** |

**结论**：country=CN 明确返回 CNY（type:state 复验落定）→ REV-2.1 币种风险关：兜底策略定为 `country=CN→CNY 主用；若个别响应币种≠预期才回退 country=US+显式标注来源`（理性兜底保留，常态无需兜底）。另确认响应形状：`prices[].{id,current:{shop,price{amount,amountInt,currency},regular,cut,voucher,flag,drm,platforms,timestamp,expiry,url},lowest:{shop,price,regular,cut,timestamp},bundled,urls}`；current/latest 时间戳为欧洲时区偏移 ISO（如 2026-08-20T01:57:22+02:00）→ 落库必须归一化 UTC（core C2 要求 Kind==Utc）。

### 实活 ③（history/v2 since 与最近变动字段）✅ 已采样

GET /games/history/v2：必需参数 `id=<uuid>`（请求 game_id/gid 均 400 "Missing required parameter 'id'"），`country=CN`，**`since` 必须是完整 ISO8601 带时间**（纯日期 2026-09-09 与 unix 秒均 400 "Invalid 'since' format"；正确例 2026-09-09T17:41:39Z）→ 200。

样本（app/4000 近 30 天，CNY）：2026-10-08 19:19 Steam 36（cut 0）；2026-10-01 21:38 Steam 18（cut 50）；2026-09-18 36；2026-09-09 19:41 Steam 18 + GreenManGaming…。字段形状 `[{timestamp,shop{id,name},deal{price{amount,amountInt,currency},regular,cut}}]`=**价格变动流水**，可直映射 core `PriceChange`/`PriceSnapshot.LastChange`。

### 实活 ②（限流重标定）✅✅ 双探定论

两轮独立实测（同为串行 ~1 rps、POST overview/v2 真实 key）：

| 轮 | 时间 | 首个 429 | Retry-After | 中位延迟 |
|---|---|---|---|---|
| probe_02 | 01:45 | 第 **137** 次 | 203s | ~1s |
| probe_03（fresh window） | 01:50 | 第 **100** 次 | 199s | 0.933s |

**实测天花板 ≈ 100 请求/窗口**（窗口≈200-300s，Retry-After≈200s 两轮一致），**与官方文档"1000 请求/5min"差 10 倍**。设计对照纪律已执行：两轮独立数据互证 + probe_03 为窗口重置后干净复验，非网络抖动误读（两轮 429 均带 Retry-After、状态码精确）。

产品侧定论：**自营限流必须远小于文档值与任务书初判的 ≤200/5min**——"能否更小"答案=必须更小。设计建议：ITAD 客户端内建令牌桶，初值 **≤60 发/5min（1 发/5s）**（距实测天花板 100/窗口 ≥2.5 倍余量），429 服从 Retry-After 且套 min(ra, cap)（接入 SN-6），403 Missing api key 立即失败不重试引导填 key。终值随 sn09_design.md 落定并写入 steam-net.md §10。

## ③ subagent 任命名单（子域互不重叠）

由我任命 3 个 dev subagent（run_in_background 派活+wave 化分批；每个 spawn 提示词已写自检循环条款+构建纪律+密钥纪律+域边界）：

| 花名 | 子域（唯一，禁互窜） | 首波任务 |
|---|---|---|
| sn-workshop-dev | `Swdm2.Steam/{Workshop,Web,Community,Resilience,Connectivity}` 现有源码+参数接线 | SN-13（ctor 可选→必填收紧，与 sysfeat S0.2 对账验证）+SN-3 契约证据（四客户端已注入验证）→ SN-1（SortKey→URL 映射）→ SN-2（排序口径统一） |
| sn-news-dev | 新增 `Swdm2.Steam/News/`（ISteamNews 主源 client+store RSS 降级+缓存+body-read 超时） | SN-7 设计文档先评审→实现（接 ThrottleBuckets.News bucket=50ms+breaker{3,30s}=SN-8 接线） |
| sn-prices-dev | 新增 `Swdm2.Steam/Prices/`（ITAD 新路径 client+LLM 适配器+PriceChannelRouter） | SN-9 设计文档（消费 core C2 DTO；403 不重试直降级；±50% 离群丢弃单测）→ 待 probe_02 限流数据+我评审后实现 |

SN-6（429 Retry-After 参数化解析）落 Resilience 归 sn-workshop-dev；SN-10 参数族重标定、SN-12/15/16、SN-14 以后波次派 sn-workshop-dev。跨域一律经我→captain，subagent 禁直接越域。

## ④ 跨域对账清单（一律经 captain）

1. sysfeat：SN-3 前置门已解除（S0.2 完成）——本域将验证 AppHost#112-114 四客户端注入链路，若现缺口经 captain 对账。
2. core：SN-9 DTO 严格以 core 已交付实现为真源（money decimal/ISO4217/PriceSnapshot 字段）。
3. gui：SN-16 预览图契约（imw 尺寸/变体）待 gui 域对账窗口。
4. dl-kernel：SN-11 退避层裁决（接线 or 删死配置）须与 dl-kernel 零重试策略对齐，裁决前经 captain。
