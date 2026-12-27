# A2 sysfeat 装配补齐批次 · 任务书+设计文档（计划先行评审稿）

生成：2026-10-11 00:0x · sysfeat-lead
状态：**待 captain 评审**（计划先行纪律：批准后 subagent 才能动产品码）
前提：B4 结案三条件已齐（2026-10-10 23:5x，双门+b4_sysfeat_failshot.md+sysfeat.md S0.1 注记）；SN-13 契约草案 captain 评审通过；A2 开工门解锁。
依据：sysfeat.md v0.2 §S0.2 / DEV_PLAN_2.1 v1.1 / sn13_contract_draft.md / b4_sysfeat_failshot.md。

## 〇、工作区与边界

- 工作区=`C:\Users\Lenovo\Desktop\程序设计\steam mod program\swdm2`（全部命令在此目录执行，首步必须 Set-Location；B3 死亡教训=工作目录错）。
- 域边界：仅改 `src/Swdm2.App/**` + `tests/Swdm2.UiTests/**`。禁碰 Swdm2.Steam/Core/Downloads 源码（ctor 收紧=steam-net 域契约侧）、gui 域文件、docs 域文档。
- 不 git commit（版本管理归 captain 统一）。

## 一、改动面清单（四项）

### 改动面 1：browse 源装配补齐（真改动 · S0.2 未覆盖唯一生产遗留）

现状（MainShellViewModel.cs:232，行号经 2026-10-11 核实未漂移）：
```csharp
var source = new CommunityWorkshopBrowseSource(AppHost.HttpFactory);
```
=只传 factory → ctor 可选参数 cache/throttler/breaker 全默认 null → **静默失效=可达门恒通/无节流/无熔断**（CommunityWorkshopBrowseSource.cs:66-70 ctor 签名，类备注"1.x 学费防护四件套"中节流桶=ThrottBuckets.CommunityBrowse 预留换桶点 + 熔断=ICircuitBreaker 均未接线）。

修复目标：
```csharp
var source = new CommunityWorkshopBrowseSource(
    AppHost.HttpFactory,
    cache: null,                          // AsyncCache 归 core/S1.3 分区缓存批次接，本批不引
    throttler: AppHost.SharedThrottler,   // AppHost.cs:80
    breaker: AppHost.SharedCircuitBreaker); // AppHost.cs:84
```
- 装配时序成立性：AppHost.Start 创建 connectivity(#76)/breaker(#78)/throttler(#47-49) 早于 MainShellVM 构造（MainShellVM 由 AppHost 启动流程产出），getter 未启动抛 InvalidOperationException=fail-fast 正确。
- cache:null 声明理由：AsyncCache TTL 归 core 域（C6 路线 B 倾向），IA 重构 S1.3 分区缓存失效+在途取消批次统一接，本批引入=范围扩大风险。**在注释中写明 cache 故意 null + 引用 S1.3**，防"半成品"误读。
- timeout/endpointOverride/cacheTtl 用类默认（类默认 cacheTtl=60s ⚠️[参数待重标定] 由 steam-net 复测后收紧，本批不新造值）。

验收判据：
1. 装配非 null：编译期+运行期断言（新增装配守护测试：LoadBrowseRealAsync 产出的 source 的 throttler/breaker 非 null——通过 internal 友元或反射断言，方法=A 域已验证模式）。
2. 可达门生效：IConnectivityState.Unreachable 时 IsCommunityReachable=false（可达门恒 true 行为消失）。
3. 节流/熔断按类契约生效（bucket=CommunityBrowse 分桶计数；RateLimited/Network 计入熔断）。
4. 零回归：Browse 族测试全绿（WorkshopBrowseD9Tests 5 + BrowseRealSourceVMTests 4 + BrowseRealSourceJourney 降级口径=ENV-DOWNGRADE PASS 或真源白天代理窗口）。

### 改动面 2：StoreSearchClient 注入复核（验收确认，非新改动）

- MainShellVM#206 `new StoreSearchClient(AppHost.HttpFactory, ...)` 经 AppHost.SharedThrottler/SharedCircuitBreaker/SharedConnectivityGate 注入=S0.2 已完成（sysfeat.md S0.2 ✅ 注记）。
- A2 动作=复核确认装配在位（只读核实，零改动）；如发现回退或缺损（行号漂移/参数缺失）→上报不走私改。

### 改动面 3：UiTests 7 处 ctor 调用复核+更新（契约测分工 sysfeat 侧）

- CommunityCommentSourceTests.cs L31/44/58/75/149/163/184（S0.2 收紧后 ctor 调用点）；L149/163/184 曾待复核（lead m00411 待复核项）。
- 动作：逐处核实 ctor 参数现状；SN-13 Q2 裁决口径=NoOp 四件套=蒸汽域交付物（sysfeat 测试侧用 NoOp 或显式 null=测试桩语义，生产装配=真实实例）。需要补传 connectivity/throttler/breaker 处按"测试桩显式化"原则补齐并守护断言；已具名传 connectivity:state 的 L31-75 保持。
- 验收：7 处全绿+守护断言在位；无 ctor 收紧导致的编译红（steam-net 域 ctor 必填化若先落地，本批同步配合=契约分工不变）。

### 改动面 4：SN-W1 sysfeat 侧两条（评估+契约测，随 A2 批次）

①**browse VM 路径 appId 非空保证**（S3.2 契约同族）：
- 现状=LoadBrowseRealAsync#229-231 已有兜底 `defaultGame.Current is { AppId: > 0 } ? new AppId(...) : new AppId(550)`（哨兵 550/L4D2）。
- A2 动作=评估哨兵显式化（哨兵值是否需要显式常量/日志标注）+ VM 路径非空保证核实（C2/C3 CommunityPageSource browse/detail 上层调用链）；契约测=断言 LoadBrowseRealAsync 在 Current=null/AppId=0 两种形态下落到哨兵且不抛。
- 依据 captain 裁决（2026-10-10 23:5x）：下载链三处强依赖非空+入队前 R1/R2 候选过滤拦截+类型不变量优于运行时检查；WorkshopItem.AppId→AppId? 第一刀归 core（不本批）。

②**R1R2 空处理契约测 sysfeat 侧**：
- LibraryPageViewModel.cs:201(.AppId.Value.ToString() 拼下载目录)+:206(new DownloadTask 第三参）。
- 语义=已批准："更新候选阶段跳过 AppId 缺省条目"（无所属游戏的物品入队列无意义，路径拼接无意义→入队前过滤；与蒸汽域 snw1_appid_consumers.md §4 建议同构）。
- A2 动作=核实现状是否已实现该语义（只读核实）；如已实现→补契约测（断言缺省条目被跳过且无异常）；如未实现→记录缺口转下波（不本批实现=S1 范围，避免越界）。

## 二、验收判据汇总（对照 sysfeat.md v0.2 §三 S0.2）

1. 断链时可达门恒 true 行为消失（四客户端=三客户端 S0.2 已完成+browse 源本批）；
2. 节流/熔断器按类契约生效（browse 源全路径）；
3. browse 源装配点全路径零测试补齐（可达门/节流/熔断守护）；
4. UiTests 7 处 ctor 全绿+守护断言在位；
5. SN-W1 ①② 评估+契约测落地（② 若未实现→缺口记录转下波）；
6. 双门：`dotnet build Swdm2.sln -warnaserror` 0-0（每步编辑后即构建，原子化）+UiTestsDriver 族门全绿（ConfigStore/Redacting/D9/Browse/Community + 新守护测）。

## 三、验证口径（SP-3 · B4 固化后）

- 测试一律用 `TestScratch.NewDir(prefix)`（B4 交付物，SP-3 口径固化进代码：env SWDM2_TEST_TMP→工作区 .dtmp\ui-scratch）；**禁直用 Path.GetTempPath()**（B2 八 FAIL 教训=沙箱 Temp ACL 假阳性族）。
- 驱动命令：`cmd /c "dotnet run --project tests/UiTestsDriver -- <filter> > out.txt 2>&1"`（workdir=swdm2；PS 级 > 写 UTF-16 判 binary；超时≤120000ms；夜间禁 FlaUI/网络旅程族=既定白天窗口口径）。
- cmd 陷阱（B4 新教训）：`if not exist D mkdir D && cmd2` 的 `&&` 被解析进 if 真分支=目录已存在时整链短路假 exit 0；用 `&` 单连接符。
- 计数诚实：pass=反射计数（[Fact]+[Theory] 行数）。

## 四、构建纪律（P0 · 原子化）

1. 每一步编辑后立即 `dotnet build Swdm2.sln -warnaserror` 保持 0 警告 0 错误（文件落盘即构建）。
2. 引用与类落地顺序：新增类型引用要么一次写全类+声明+引用，要么先注释声明再写类；禁止半成品编译态留仓库。
3. 禁止半成品停盘：中断时工作树必须 0-0 可编译。
4. CS0246 假阳性第一嫌疑=wpftmp/bin/obj 陈旧，处置=`rmdir /s /q src\Swdm2.App\bin src\Swdm2.App\obj` 重建而非改代码；先 findstr+反射核实类存在再动代码。
5. 串行构建锁（全局 .buildtmp 父级，captain 21:33 终案）：跑构建前确认无其他域构建占用（App 域链不进 Core/Steam 闭包可与 DL/蒸汽链并行）。

## 五、风险与决策记录

- cache:null 是本批显式决策（AsyncCache TTL 归 core C6/S1.3，防范围扩大）→须代码注释+本文件双记录，防后任误读为遗漏。
- 哨兵 550 保留（R12/S1.2 会随 IA 重构演进；本批只评估不演进）。
- SN-13 NoOp 四件套=蒸汽域交付物待落地：本批测试侧遇 null 语义=显式 null+注释（测试桩），不引 NoOp（避免跨域等待）。
- 密钥纪律：本批无密钥接触面（装配不涉 ITAD/LLM）；仍遵守扫库纪律。

## 六、交付报告格式（自包含）

①改动文件清单（含行号）②接口最终签名③构建 0-0 证据+测试结果（新测计数+全量回归数字）④任何偏差或 discovered 缺口⑤若中断，当前工作树状态（必须 0-0 可编译）。
