# B4 sysfeat FAIL-SHOT 复现+修复交付报告

交付人：B4（sysfeat-lead 下派，继任已死 B3；parent agent da9c6491-8b1d-4347-9a27-2ba07fdb003c）
日期：2026-10-10（21:00 开工 → 23:50 收尾）
任务：复现+修复 B2 交付的 S0.1/S0.2 的 8 条 FAIL-SHOT（B2 宣称 0-0 全绿但 test_b2.txt 矛盾）
工作区：`C:\Users\Lenovo\Desktop\程序设计\steam mod program\swdm2`（B3 死亡根因=工作目录错；B4 全程在此目录）

## 一、复现结果表（8 条 × 复现/根因/修复）

| # | 测试（test_b2.txt 行号） | B4 复现 | 根因 | 修复后状态 |
|---|---|---|---|---|
| 1 | L48 `RedactingTextFormatterTests.File_Pipeline_Output_Has_No_Plaintext` | ✅ 精确复现（无 TMP 重定向，`repro_b4_red_notmp.txt`：FAIL@RedactingTextFormatterTests.cs:74，`UnauthorizedAccessException: Access to the path 'C:\Users\Lenovo\AppData\Local\Temp\swdm2_d15_file_656e1dee' is denied.`） | 系统 %TEMP% 写被 harness 沙箱拒（ERROR_ACCESS_DENIED） | **PASS**（`b4_out_red_fix.txt` 4/4，无 TMP 重定向自然口径） |
| 2 | L108 `BrowseRealSourceJourneyTests.Real_Source_Renders_Real_Items_And_Enqueues_Download` | 未以 FAIL 形式复现；TMP 重定向+代理 env 复跑=**ENV-DOWNGRADE 合法降级 PASS**（`repro_b4_browse_proxy.txt`：`pass=1 fail=0 in 98692ms`，"真源 91s 不可达，错误横幅明确显示"，测试体 L78-86 设计内验收 3 通道） | 网络环境假阳性嫌疑：steamcommunity.com 需 127.0.0.1:7897 代理（拓扑事实）；.NET HttpClient 默认不读 HTTP_PROXY env，走系统 WebProxy。B2 当时（10-09 13:37）FAIL 堆栈不可得（test_b2.txt 仅 FAIL-SHOT 行） | PASS（降级口径）；真源真绿待白天代理窗口复跑（见 §五） |
| 3 | L109 `WorkshopBrowseD9Tests.Current_Game_Text_Responds_To_Bind_Immediately` | ✅ 精确复现（`repro_b4_d9red_notmp.txt`：FAIL@WorkshopBrowseD9Tests.cs:69，`UnauthorizedAccessException: ...Temp\swdm-d9-c73fe588... is denied.`；其余 4 条纯逻辑 D9 测试 PASS） | 同 #1 | **PASS**（`b4_out_d9_fix.txt` 5/5，自然口径） |
| 4 | L147 `ConfigStoreTests.UpdateSection_Creates_File_When_Missing` | ✅ 精确复现（`repro_b4_cfg_notmp.txt`：Assert.True() Failure@ConfigStoreTests.cs:43=IsOk false） | 同 #1（UpdateSection 写阶段返回 WriteFailed） | **PASS**（`b4_out_cfg_fix.txt` 6/6，自然口径） |
| 5 | L148 `UpdateSection_Merges_Unrelated_Sections` | ✅ 精确复现（Assert@:58） | 同 #1 | **PASS** |
| 6 | L149 `UpdateSection_Move_Failure_Is_Explicit_Error` | ✅ 精确复现（`UnauthorizedAccessException@ConfigStoreTests.cs:134`，路径 `...Temp\swdm_s01cfg_d989847a-...\config.json`） | 同 #1 | **PASS** |
| 7 | L150 `UpdateSection_Overwrites_Same_Section_Preserves_Others` | ✅ 精确复现（Assert@:79） | 同 #1 | **PASS** |
| 8 | L151 `UpdateSection_Unreadable_Existing_Aborts_Without_Clobbering` | ✅ 精确复现（`DirectoryNotFoundException@ConfigStoreTests.cs:113`=级联：L109 UpdateSection 写失败→文件从未创建→L113 FileStream 开不存在文件） | 同 #1（级联效应） | **PASS** |

同族唯一 PASS 项 `ReadSection_Missing_Section_Returns_Ok_Null`（L146）：B2 与 B4 均PASS——其 L92 虽调 UpdateSection 但**不断言 IsOk**（lead 决定性线索成立：失败=UpdateSection 写阶段返回 Fail 非抛异常）。

## 二、根因分析

### 2.1 真根因（运行时证据链，非静态推测）

**七条非网络 FAIL 的统一根因=harness 沙箱对系统 %TEMP% 的写拒绝（ERROR_ACCESS_DENIED），触发条件=未做 SP-3 TMP/TEMP 重定向。**

证据链（四层交叉）：
1. **对照复现实验**：
   - 无 TMP 重定向 → 7 条 FAIL 精确复现（异常类型/行号/级联模式与 B2 一致，时间戳簇 133723/133724 同源）；
   - 有 TMP 重定向（`set TMP=%CD%\.dtmp\tmp_b4`）→ 同 7 条全绿（`repro_b4_cfg.txt` 6/6，2217ms）。
2. **宿主排除**：直跑 `UiTestsDriver.exe`（绕过 `dotnet run` 宿主）与 dotnet 托管同型同位失败（`repro_b4_cfg_directexe.txt`，UnauthorizedAccess@:134 新 guid / DirectoryNotFound@:113）→ 非 dotnet 宿主层问题，=非 shell 二进制普遍受沙箱拒。
3. **反向对照探针**：同一 bash 工具内 cmd `mkdir %TMP%\b4d1`+写读成功（CMD_DIR OK）；PowerShell（.NET 进程）`New-Item b4d2`+Set-Content 成功（PS_DOTNET_DIR_OK）→ 系统临时目录本身可写、cmd/PS shell 不受限，**唯独测试 exe 进程被拒**——沙箱按可执行映像判定（shell 白名单内、工作区 exe 外）。
4. **同世纪号旁证**：UiTestsDriver `Program.cs:1-2` 头注释"沙箱内 `dotnet test` 的 testhost 启动即崩（SetParentProcessExitCallback → Win32Exception(5)）"与 `:27-28` "SendInput 首调被 Win32(5) 拒"——ERROR_ACCESS_DENIED 同机制在驱动内已有两处先例，SP-3 驱动模式的存在本身即为此环境量身定制。

B2"0-0 全绿"宣称与 test_b2.txt 168 行 8 FAIL 的矛盾=**复现口径缺失**：B2 跑测试时未执行 SP-3 的 TMP/TEMP 重定向（lead 静态核实链"测试 TmpPaths()=真实 GetTempPath，未见重定向"与 B3 遗留 run_b3_cfg.bat 内显式重定向逻辑互为印证）。

### 2.2 对 lead 静态核实链的核验结论

- ✅ **ConfigStore.cs 产品代码零缺陷**（L96-136 UpdateSection 静态读全量→节替换→CreateDirectory+WriteAllText(tmp)+File.Move 原子写，catch→Fail(WriteFailed) 显式返回，忠实符合 S0.1 契约"失败显式不静默"）；零改动。
- ✅ ReadSection_Missing 唯一 PASS 定位线索成立（L92 预写不断言 IsOk）。
- ✅ 失败方式=UpdateSection 返回 Fail（3 条 IsOk=false）+抛异常（2 条直接抛 UnauthorizedAccess/级联 DirectoryNotFound）两种形态并存，均在写阶段。
- ✅ D9 串连带成立：D9 测试 tempRoot 创建即被拒（:69 CreateDirectory 抛 UnauthorizedAccess，未走到 svc.Bind），与 ConfigStore 同族同因。
- ✅ 网络证据成立：L108 邻接 ENV-DOWNGRADE 语义；本机 steamcommunity.com 需 7897 代理，HttpClient 不读 env 代理变量。
- ❌ **"TMP 重定向缺失/并发/路径/权限/注入错配"五候选中证实第一项**（TMP 重定向缺失=唯一真因），其余四项以证据排除（并发不存在=单线程串行测试；路径本身合法=同路径 cmd/PS 可写；权限=同一用户态 token，非 ACL 问题；注入=ConfigStore 注入的 PathService 正确）。

### 2.3 B3 死亡教训（正名+教训）

- lead 交接称 B3"零复现成果"——**误判**：B3 在被休眠 kill 前已留下有效复现证据 `swdm2\test_b3_cfg.txt`=**6/6 PASS（带 TMP 重定向）**；仅上级目录 `..\test_b3_cfg.txt`=MSB1009（首次尝试工作目录错）。B3 修正过路径并跑出绿证据，只是来不及写报告即被 15:07 机器休眠 kill。
- 教训一（交接口径）：判 subagent 死亡应先穷尽其全部痕迹（含正反两份输出文件），MSB1009 一份=首次尝试错误，不代表全程零成果。
- 教训二（死亡模式新增）：**cmd 解析陷阱**`if not exist D mkdir D && cmd2`——`&&` 被解析进 if 真分支，D 已存在时整条链短路（exit 0 但命令未执行、无输出文件）。B4 实测踩坑一次（bash-161 假 exit 0）。正确写法=用 `&` 单连接符或块语句。
- 教训三（纪律失效模式）：SP-3 TMP 重定向纯人工口径两任（B2/B3）踩坑（B2 未重定向致 8 FAIL 假象；B3 首跑目录错）→ 人工纪律必须固化进代码（本报告 §三 的修复即为此）。

## 三、修复 diff 清单（文件:行:改了什么）

**产品代码零改动**（ConfigStore.cs / DefaultGameService.cs / AppHost.cs 均未动——静态+运行时双核实无缺陷，"修真缺陷"的缺陷在测试口径层非产品层；未删任何测试、未弱化任何断言）。

测试侧 4 文件（均属允许边界 tests\Swdm2.UiTests）：

1. **新增 `tests\Swdm2.UiTests\TestScratch.cs`**（42 行，internal static）：SP-3 TMP/TEMP 重定向口径固化进代码——`Root` 解析顺序=env `SWDM2_TEST_TMP`（显式可写目录）→ 工作区 `.dtmp\ui-scratch`（BaseDirectory 上溯五级，与 UiTestsDriver Program.cs 的 artifactsDir 同构；`.gitignore` 已覆盖 `.dtmp/`）；`NewDir(prefix)` 在根下建唯一子目录并返回（调用方按原清理语义自洁）。
2. `tests\Swdm2.UiTests\Tests\Configuration\ConfigStoreTests.cs:25-29` TmpPaths()：`Path.Combine(Path.GetTempPath(), "swdm_s01cfg_"+Guid)` → `TestScratch.NewDir("swdm_s01cfg_")`（+`using Swdm2.UiTests;`）。
3. `tests\Swdm2.UiTests\Tests\Browse\WorkshopBrowseD9Tests.cs:68`：`Path.Combine(Path.GetTempPath(), $"swdm-d9-{Guid:N}")` → `TestScratch.NewDir("swdm-d9-")`（+`using Swdm2.UiTests;`；:69 原生 CreateDirectory 幂等保留）。
4. `tests\Swdm2.UiTests\Logging\RedactingTextFormatterTests.cs:73`：`Path.Combine(Path.GetTempPath(), "swdm2_d15_file_"+...)` → `TestScratch.NewDir("swdm2_d15_file_")`（:74 原生 CreateDirectory 幂等保留）。

语义不变性声明：三处仅替换 scratch 目录位置（系统 temp → 工作区 .dtmp），**断言强度、被测逻辑、测试可见性行为一概不变**；scratch 位置与 ConfigStore/DefaultGameService/RedactingTextFormatter 的被测语义无关。

## 四、双门证据

### 门 1：构建 0-0
`b4_build.txt`（`dotnet build Swdm2.sln -warnaserror`，3.80s，11 项目全重建含 Swdm2.UiTests 重编译）：
```
已成功生成。
    0 个警告
    0 个错误
```

### 门 2：测试（SP-3 口径与自然口径双过）

| 口径 | 族 | 计数 | 证据文件 |
|---|---|---|---|
| **自然口径（无 TMP 重定向，修复后）** | ConfigStoreTests | pass=6 fail=0（2308ms） | `b4_out_cfg_fix.txt` |
| 同上 | RedactingTextFormatterTests | pass=4 fail=0（3572ms） | `b4_out_red_fix.txt` |
| 同上 | WorkshopBrowseD9Tests | pass=5 fail=0（601ms） | `b4_out_d9_fix.txt` |
| TMP 重定向+代理 env | BrowseRealSourceJourneyTests | pass=1 fail=0（98692ms，ENV-DOWNGRADE 合法降级） | `repro_b4_browse_proxy.txt` |
| 自然口径（修复前复现对照） | 上述四族 | 7 FAIL 精确复现 | `repro_b4_cfg_notmp.txt`/`repro_b4_d9red_notmp.txt`/`repro_b4_red_notmp.txt` |
| 全量 UiTests（未完成） | 截至 Downloads 族 L198/255 行 | 其前**全 PASS 零 FAIL**（含 ConfigStore 6/6 L176-181、Redacting 4/4 L48-51 转绿） | `b4_out_full.txt` |

**修复的核心证明=自然口径（无任何人工重定向）下 7/7 转绿**：TestScratch 已把 SP-3 口径固化进代码，根因消除，不再依赖 runner 记得设环境变量。

全量 Ui 门未跑完：止于 Downloads 族（L198），后续冒烟/网络旅程族（FlaUI 真窗+90s 真源等待）夜间 degraded 挂死——与 M5 leader 同族记录（"首跑 230 行挂死于网络旅程区"）一致，属既定的 10-11 日上午白天窗口口径（用户在游戏中不让跑全量），**非本修复引入的回归**。

## 五、未决项

1. **BrowseRealSource 真源真绿复验**：本次为 ENV-DOWNGRADE 合法降级 PASS（failBanner 明确显示网络不可达=验收 3 通道）。steamcommunity.com 真条目渲染需白天窗口+7897 代理+应用内代理配置（StatusBar_ProxyMode/ProxyConfigure 入口）确认，标注**待复验**（设计对照纪律：不把夜间网络获取失败读成"测试不存在/测试有缺陷"）。
2. **全量 Ui 门 255 测白天窗口复跑**（Captain 既定 10-11 日上午窗口）：本次 L198 行其前全绿零 FAIL，冒烟+旅程族未跑。
3. **HttpClient 代理链路**：env HTTP_PROXY/HTTPS_PROXY 对 .NET HttpClient 无效（走系统 WebProxy）；如需自动化跑 BrowseRealSource 真绿，需应用内代理配置或系统代理设置——属 steam-net/gui 域口径，非 sysfeat 域。
4. **沙箱机制上游**：harness 沙箱对非 shell exe 的系统 temp 写拒绝（ERROR_ACCESS_DENIED）是环境层事实；TestScratch 是绕过而非治愈，若未来 harness 沙箱策略变化需重测。

## 六、交接建议

1. **A2 批次可以开工**：sysfeat S0.1 ConfigStore+DefaultGameService 已为本轮根因正名（产品零缺陷），TestScratch 口径固化完毕；lead 的 B4 结案三条件（TMP 全绿双门+b4 报告落盘+sysfeat.md 加注）满足双门与报告两项，sysfeat.md 加注请 lead 执行后开 A2（CommunityCommentSource ctor 收紧 SN-13）。
2. **run_b3_cfg.bat 的正确口径可复用**：B3 遗留脚本（已随清理删除，要点转录于此）= `cd /d swdm2` + `set TMP=%CD%\.dtmp\tmp_b3` + `dotnet run --project tests/UiTestsDriver -- <filter>`；但**注意 cmd 陷阱**：mkdir 哨兵后必须用 `&` 不能用 `&&`。
3. **新建 scratch 依赖测试一律用 TestScratch**：任何新 UiTests 若需要临时目录，用 `TestScratch.NewDir(prefix)` 而非 `Path.GetTempPath()`，避免重蹈 B2 口径缺失覆辙；显式覆盖目录可用 env `SWDM2_TEST_TMP`。
4. **判 subagent 生死三通道**（lead 侧可复用规律，本轮 B3 正名得出）：目标文件 mtime 探针+全树写盘热点扫描（排除 bin/obj）+dotnet 进程 StartTime/CPU 活体；先证死再处置，MSB1009 一类单文件错误不代表全程零成果。
5. B4 证据文件（repro_b4_*.txt / b4_*.txt）保留于工作区根直到 lead 验收归档后清理。
