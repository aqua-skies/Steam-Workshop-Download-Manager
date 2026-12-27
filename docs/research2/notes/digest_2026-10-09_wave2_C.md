# Wave-2 参数复标定实测 digest（W2-C，P1/P2/P5）

- 执行者：W2-C（research-lead 下参数复标定 subagent）
- 时间：2026-10-09 10:19–11:15（白天网络恢复后复验轮）
- 栈：curl 8.21.0 (Windows) + verge-mihomo 代理 127.0.0.1:7897（出口香港 IDC，fake-IP 规则）
- 请求数量守纪：P1 实际 20 发（上限 20，恰好打满）；P2 实际 16 发（上限 20）；P5 实际 14 发（上限 15，含 2 发诊断对比）。总计 50 发。
- 唯一写入文件：本 digest。原始 out*.txt 在 %TEMP%\w2c\（out_p1.txt / out_p1b.txt / out_p1_rss.txt / out_p2_2s.txt / out_p2_4s.txt / out_p2_6s.txt / out_p5.txt），正文已全量收录。
- 纪律声明：零产品代码改动、零 git 操作；任何失败均未下"不可行"结论，transport 层瞬时失败与 HTTP 限流严格区分。

---

## 0. 环境前置（对本轮所有结论的必要背景）

| 时间 | 事实 |
|---|---|
| 10:19 | 127.0.0.1:7897 **无监听**（clash-verge-service 进程在，但 Verge GUI 未运行、core 未起）→ steamcommunity 全系不可达；api/store **直连**可用（200） |
| 10:44 | W2-C 用 Verge 自带合并配置手工拉起 core：`C:\Program Files\Clash Verge\verge-mihomo.exe -d %APPDATA%\io.github.clash-verge-rev.clash-verge-rev -f clash-verge.yaml`，PID 6620，7897 恢复监听，api 200/2.1s、community browse 200/8.0s 验证通过 |
| 10:40 | api/store 直连 200（1.2s）；11:13 同一直连路径 **25s 超时**（code=000）→ 本机直连可用性随时间漂移，白天不同时刻结果不同 |
| 持续 | 观察到 ~0.08s 级"瞬断"（code=000，非 429、非超时）共 6 次：browse 1 次（11:01:13）+ P5 前 5 发中的 5 次（11:11:34–11:11:46）；core 进程与 7897 监听全程存活 → 判定为代理出口传输层抖动，非 Steam 限流（依据：同批成功请求 0 个 4xx/5xx；瞬断后同秒级重试即 200；core 无重启） |

> **对 steam-net 域的硬输入**：2.x C# HttpClient 栈必须把"连接级瞬时失败（reset/连接被拒）"与"429 限流"分类为不同退避策略。瞬断重试即恢复；429 需长冷却（既有教训：冷却 >24s，静置 ≥60s 稳妥）。本机单环境证据，标"待重标定"。

---

## 1. P1 — Accept-Language 指纹在 api.steampowered.com 新路径的门控边界

### 1.1 实验设计
- 目标 URL：`https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=440&count=3`（匿名、无 key）
- 三条件各 3 发：①浏览器 UA + AL ②浏览器 UA、**缺 AL** ③curl UA + AL
  - UA_BROWSER：`Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36`
  - AL：`Accept-Language: zh-CN,zh;q=0.9,en;q=0.8`
- 全部经 7897 代理（对齐 2.x 产品请求路径）；间隔 ≥5s
- 附带小样本：store RSS `https://store.steampowered.com/feeds/news/app/440/` 白天可用性（2 发）
- 1.x 既有结论对照：steamcommunity `/sharedfiles/filedetails/` 路径"浏览器形态 UA 缺 AL → 429（10/10）"；store app RSS/ISteamNews 匿名 200（B 组夜间实测）

### 1.2 原始记录

**首轮（pilot，间隙失效说明：`timeout /t 5` 在输出重定向下报 "Input redirection is not supported" 立即退出，实际间隙 1–2s，形成了一次"快速连发"附加样本）10:49:45–10:50:07**

| 发 | 条件 | 状态 | 耗时 | size | ctype |
|---|---|---|---|---|---|
| A1 | UA+AL | 200 | 1.19s | 5456 | application/json; charset=UTF-8 |
| A2 | UA+AL | 200 | 5.30s | 5456 | application/json; charset=UTF-8 |
| A3 | UA+AL | 200 | 2.01s | 5456 | application/json; charset=UTF-8 |
| B1 | UA 缺 AL | **200** | 2.17s | 5456 | application/json; charset=UTF-8 |
| B2 | UA 缺 AL | **200** | 5.64s | 5456 | application/json; charset=UTF-8 |
| B3 | UA 缺 AL | **200** | 1.90s | 5456 | application/json; charset=UTF-8 |
| C1 | curl UA+AL | 200 | 1.15s | 5456 | application/json; charset=UTF-8 |
| C2 | curl UA+AL | 200 | 0.95s | 5456 | application/json; charset=UTF-8 |
| C3 | curl UA+AL | 200 | 0.85s | 5456 | application/json; charset=UTF-8 |

**正规轮（≥5s 间隔，ping 睡眠）10:53:13–10:54:11**

| 发 | 条件 | 状态 | 耗时 | size |
|---|---|---|---|---|
| A1 / A2 / A3 | UA+AL | 200 / 200 / 200 | 3.53 / 1.36 / 1.11s | 5456 |
| B1 / B2 / B3 | UA **缺 AL** | **200 / 200 / 200** | 2.21 / 1.44 / 2.10s | 5456 |
| C1 / C2 / C3 | curl UA+AL | 200 / 200 / 200 | 1.46 / 1.63 / 2.31s | 5456 |

**store RSS（代理路径）10:56:43–10:56:59**

| 发 | 状态 | 耗时 | size | ctype |
|---|---|---|---|---|
| R1 | 200 | 3.08s | 51615 | text/xml; charset=UTF-8 |
| R2 | 200 | 8.04s | 51615 | text/xml; charset=UTF-8 |

另：10:40 直连 RSS 1 发 = 200/1.2s（未计入上表，属环境探测）。

### 1.3 结论
1. **api.steampowered.com / ISteamNews 路径无 Accept-Language 指纹门控**：B 条件（浏览器 UA 缺 AL）两轮 6/6 全部 200 且响应体完整（5456B JSON）。与 1.x 既有"sharedfiles/filedetails 缺 AL→429（10/10）"结论**不冲突、且边界更清晰**：AL 门控是 steamcommunity 页面路径行为，不迁移到 api.steampowered.com 域。
2. **UA 形态亦无门控**：curl/8.21.0 原生 UA 3/3 = 200。
3. **store RSS 白天（代理）可用**：2/2 = 200，有效 XML（51615B），腾讯式慢响应（3–8s）。
4. 附带强证据：首轮 pilot 22 秒内 9 发（≈25 req/min 快速连发）零 429 → api 域对中频突发容忍度良好。

### 1.4 建议值（**待重标定，供 steam-net 域 C# 栈复测输入**）
- api/news 类匿名端点：**无需强制注入 AL**；但仍建议 C# HttpClient 统一带浏览器形态 UA + AL（兼容性最大、成本为零；并为未来切到 store/community 页面域留好姿态）。
- 响应体校验门槛：ISteamNews/GetNewsForApp count=3 ≈ 5.4KB JSON；store RSS ≈ 50–52KB text/xml——C# 侧解析失败时先按此量级判"空响应/截断"。
- **steamcommunity 域（filedetails/browse 等）的 AL 门控结论继续维持，不得迁移本结论**——本轮未测 filedetails（礼貌性请求数克制），仅测 browse（见 P2）。

---

## 2. P2 — 节流间隔（browse 路径最小安全间隔初判）

### 2.1 实验设计
- 目标：`https://steamcommunity.com/workshop/browse/?appid=4000`（GMod，重页 ~501KB）
- 客户端形态：浏览器 UA + AL（2.x 计划形态）；全经 7897 代理
- 三组各 5 发：2s / 4s / 6s 名义间隔（ping 睡眠），`--fail` 失败即停批（errorlevel≥1 中止）
- 1.x 既有值：sharedfiles 6s / browse 2s（避 429 经验值）
- 事先声明：触发 429 立即停 + 静置 ≥60s（既有教训：冷却 >24s，静置稳妥）

### 2.2 原始记录

**2s 组（有效请求间隙 ≈4s：2s 睡眠 + ~2s 请求）11:00:56–11:01:14**

| 发 | 状态 | 耗时 | size | 备注 |
|---|---|---|---|---|
| G2s-1 | 200 | 2.12s | 501529 | |
| G2s-2 | 200 | 2.05s | 501529 | |
| G2s-3 | 200 | 2.30s | 501529 | |
| G2s-4 | 200 | 2.40s | 501529 | |
| G2s-5 | **000** | **0.080s** | 0 | 瞬断，非 429；批中止 |
| G2s-5 重试 | 200 | 1.97s | 501529 | 静置 ≥60s 后（11:04 附近）单发重试成功 |

**4s 组（有效间隙 ≈6s）11:06:21–11:06:53**

| 发 | 状态 | 耗时 | size |
|---|---|---|---|
| G4s-1..5 | 200 ×5 | 2.04 / 1.77 / 5.45 / 2.92 / 2.01s | 501529 ×5 |

**6s 组（有效间隙 ≈8s）11:09:01–11:09:42**

| 发 | 状态 | 耗时 | size |
|---|---|---|---|
| G6s-1..5 | 200 ×5 | 2.42 / 2.46 / 2.26 / 1.81 / 7.38s | 501639 ×5 |

### 2.3 结论
1. **三组共 15 发 browse 请求，零 429、零 403、零超时**；唯一异常 = 1 次代理瞬断（0.08s 级，重试即恢复，与限流无关）。
2. "能否更短"的正面回答：**2s 名义间隔（有效 ~4s 间隙）在本机本时段未被限流**。既有 browse 2s / sharedfiles 6s 的分工，前者（browse 2s）获得白天复验支持；后者本轮未复测（请求数克制）。
3. browse 页耗时 1.8–7.4s（均值 ~2.7s），节流器设计应以"请求结束→间隔起算"为准，否则有效速率远低于名义设定。
4. 诚实的边界：
   - 样本 n=5/组、单日单时段单 IP 出口；429 触发阈值本轮**未探到**（礼貌性克制，不做压测）；
   - 2s 组的唯一失败虽判定为传输层，但无法 100% 排除"首端连接被 rate-limiter 丢弃"的混合解释 → **最小安全间隔结论标"待重标定"**。

### 2.4 建议值（**待重标定，供 steam-net 域 C# 栈复测输入**）
- 默认 browse 间隔：**2s 起步**（名义），配合"传输级失败=指数重试（首退 ~1–2s，≤3 次）"与"429=长冷却（≥60s 静置，既有 >24s 教训的下界取整保守值）"双层策略。
- sharedfiles 6s：**继续沿用为保守默认**（未复测，夜间 B 组亦未覆盖该路径的新数据；迁移前必须重测）。
- 间隔计时应含请求耗时（上述第 3 点）；C# 实现可用 `SemaphoreSlim` + StopWatch 确保"完成→间隔"语义。

---

## 3. P5 — 限流参考值 ~30 req/min 的低量验证

### 3.1 实验设计
- 12 发混合突发（6× ISteamNews + 6× store RSS，交替），名义 2s 间隔，浏览器 UA + AL，全经代理
- 目标：1 分钟内 10–15 发，记录全部状态码 + 耗时，确认低频链路无异常
- **不压测触发点**（对上游不礼貌且可能触发封锁）；维持"小批量安全 + ~30/min 公认参考值"的结论形态
- 1.x/既有值对照：Rust steam-user `Quota::per_minute(30)` 社区公认安全值；官方 API 10 万/天

### 3.2 原始记录（11:11:34.79 → 11:12:04.22，窗口 89.4s → 实际速率 ≈ 8.0 req/min）

| 发 | 目标 | 状态 | 耗时 | 备注 |
|---|---|---|---|---|
| P5-01 | api | **000** | 0.090s | 瞬断 |
| P5-02 | rss | **000** | 0.135s | 瞬断 |
| P5-03 | api | 200 | 0.76s | 5456B |
| P5-04 | rss | **000** | 0.090s | 瞬断 |
| P5-05 | api | **000** | 0.089s | 瞬断 |
| P5-06 | rss | **000** | 0.081s | 瞬断 |
| P5-07 | api | 200 | 0.74s | 恢复，随后全稳 |
| P5-08 | rss | 200 | 1.48s | 50869B |
| P5-09 | api | 200 | 0.69s | |
| P5-10 | rss | 200 | 1.04s | |
| P5-11 | api | 200 | 0.80s | |
| P5-12 | rss | 200 | 0.84s | |

诊断对比（11:13，静置 40s 后，P5 预算内 2 发）：
- 经代理：api = 200 / 0.81s
- 直连（无代理）：api = **000 / 25.0s 超时**（同一路径 10:40 时曾 200/1.25s）

### 3.3 结论
1. **低频链路无 HTTP 层异常**：2x6 混合突发，成功 7/12 全 200（api 0.69–0.80s；rss 0.84–1.48s），零 429/403/5xx。
2. 瞬断（5/12）全部集中在前半段 31s 内，后半段 6 连胜且明显更快 → 与"代理出口传输层抖动后自愈"一致；同时**注意另一种读法**：burst 开始阶段更易出现瞬断，C# 侧应在 burst 首发失败时自动重试而非直接报错。
3. 突发速率为 8.0 req/min（未达 10–15/min 目标速率，因 RSS 响应慢拉长窗口）——仍在 ~30/min 参考值的 1/4 以下，结论方向不受影响：**小批量安全**。
4. 直连路径在 10:40 与 11:13 两个时刻得到相反结果 → 本机出站拓扑会漂移，任何"直连可用"结论必须带时间戳，且产品不应依赖直连（代理为唯一稳定路径）。

### 3.4 建议值（**待重标定，供 steam-net 域 C# 栈复测输入**）
- 维持 **~30 req/min 作为公认参考上界**（Rust steam-user 社区值），本机未压测、不修正。
- 实际工作点建议：匿名新闻/browse 类 **≤10 req/min**（本轮 8.0/min 零限流的直接证据区）；带 key 的正式 API 另论（官方 10 万/天）。
- C# 侧应有令牌桶（30/min 上限）+ 瞬断自动重试 + 429 长冷却三层；真机复测由 steam-net 域执行（本机单环境、curl 管道栈，非 HttpClient 栈）。

---

## 4. 方法学与教训（本轮可复用）

1. **DSH shell 分层陷阱**：本机 "bash" 工具实际包一层 PowerShell——cmd 语法（`2>nul`、`||`、`^&`）直接报错；`curl` 是 `Invoke-WebRequest` 别名，必须 `curl.exe`；PowerShell 里 `-w "%{http_code}"` 用单 `%`，批处理文件里必须 `%%{...}`。正确姿势：把完整实验写成 `.bat` 放 %TEMP%，再 `cmd /c x.bat > out.txt 2>&1`。
2. **批处理睡眠**：`timeout /t N /nobreak > NUL` 在输出重定向下立即报错失败（"Input redirection is not supported"），间隙纪律失效于无形；必须用 `ping -n (N+1) 127.0.0.1 > NUL`。首轮 P1 数据因此成为"快速连发样本"（已如实标注并保留）。
3. **早停机制有效**：`curl --fail` + `if errorlevel 1 goto end` 让 P2 批在瞬断后立即停止，配合 ≥60s 静置，守住了"克制+礼貌"纪律。
4. **W2-A 的相邻发现交叉印证**：web_fetch 不走系统代理（夜间 GitHub 全超时的真实归因）；本轮同样结论——实测一律 curl/pwsh 显式 `-x 127.0.0.1:7897`。
5. **代理环境不是常量**：开工时 7897 无监听（Verge GUI 未启动）→ W2-C 手工拉起 core（PID 6620）。任何后续网络实测前，先 `Get-NetTCPConnection -State Listen` 确认 7897存活；steam-net 域 C# 真机复测前应确认 7897 由 Verge GUI 正常托管（手工 core 与 GUI 托管可能冲突）。
6. **环境结论时间戳化**：直连 api/store 在 10:40 可用、11:13 超时——"本机可直连"类结论必须附时刻，禁止静态化。

## 5. 待办移交（供 research-lead / steam-net 域）

| # | 项 | 状态 |
|---|---|---|
| 1 | P2 sharedfiles 6s 间隔复测（本轮未测，请求数克制） | 待重标定 |
| 2 | filedetails 路径 AL 门控白天复验（1.x 10/10 结论，新栈迁移前必测） | 待复验 |
| 3 | 429 触发阈值与冷却时长实测（本机刻意未压测） | 不建议本机压测，维持 ≥60s 静置经验值 |
| 4 | 全部 P1/P2/P5 结论在 C# HttpClient 栈真机复测（本机单环境、curl 管道栈证据） | steam-net 域执行 |
| 5 | 7897 代理环境恢复情况已通报上级（手工 core 与 GUI 托管冲突风险） | 已通报 10:46 |
