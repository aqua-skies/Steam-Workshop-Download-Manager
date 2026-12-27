# SN-09 Prices 测试收尾报告 3（wave-E / sn-prices-tests3）

日期：2026-10-11 01:0x · 交付人：sn-prices-tests3（spawn 方 de60b4f2）

## 1. 交付摘要

| 项 | 结果 |
|---|---|
| Prices 测试规模 | **74 个测试方法**（8 测试文件；[Theory]+InlineData 展开 39 组，零 MemberData/ClassData） |
| tests 构建（-warnaserror) | **0 警告 0 错误**（pr3_build10.txt;src 亦 0-0 pr3_buildsrc.txt) |
| SteamTestsDriver 全量 | **pass=369 fail=7 skip=0**（pr3_d9.txt） |
| Prices 域失败数 | **0**（7 fail 全在 News 域，归 sn-news-fix3,非本域） |
| 回归对照 | 基线 276/11 → 369/7(News 在线 3=夜间网络 flaky 归 News 域复验） |
| src 缺陷修复 | 2 处（测试暴露的真实缺陷，仅缺陷点） |

## 2. xUnit2013 清债证据（任务①）

`swdm2/tests/Swdm2.Steam.Tests/Prices/TokenBucketRateGateTests.cs`:
- **:39** 修前 `Assert.Equal(1, time.FireTimes.Count)` → 修后 `Assert.Single(time.FireTimes); // 恰一次...`
- **:54** 修前同型 → 修后 `Assert.Single(time.FireTimes); // 一次 DelayAsync 放行...`

编译层证据：pr3_build4/5/10 = tests 0 警 0 错（-warnaserror，xUnit2013 已升为 error 的状态下通过）。d3 起运行时无 xUnit2013 相关失败。

## 3. TokenBucket 复验（任务②）

**通过。** 前任断言修复（空桶=await DelayAsync 补充后重试，非立即失败）经三轮 driver 全量验证：d3/d5/d8/d9 全量中 TokenBucketRateGateTests 9 方法**零失败**。暂停期=Fail(RateLimited) 不消耗令牌、NotifyRateLimited 钳 MaxPause=300s 等分支同步锁定。

## 4. 续写测试清单（任务③，六子域覆盖）

| 文件 | 方法数 | InlineData | 子域 |
|---|---|---|---|
| ItadClientsTests.cs | 20 | 4 | Itad(Http/Lookup/Overview/History) |
| ItadKeyFileSourceTests.cs | 7 | 0 | ItadKey(FileSource/缺失/读失败） |
| TokenBucketRateGateTests.cs | 9 | 0 | Rate(TokenBucket 全状态机） |
| PriceErrorContractTests.cs | 4 | 12 | Router(错误码契约枚举） |
| PriceCacheTests.cs | 7 | 3 | Cache(TTL stale-while-revalidate/工厂异常/Clear) |
| LlmPromptBuilderTests.cs | 6 | 5 | Llm(PromptBuilder 三铁律/JSON 契约） |
| LlmPriceChannelTests.cs | 9 | 10 | Llm(离群/拒绝/HTTP 状态/未配置） |
| PriceChannelRouterTests.cs | 12 | 5 | Router(降级矩阵①-⑤/InferChange/缓存键） |

辅助文件：PriceTestSupport.cs(StubHttpMessageHandler/RecordingCircuitBreaker/CancelingTimeProvider,内部桩）。
原 31 测 + 新 43 测 ≈ 74；**不使用 MemberData/ClassData**(driver GetData 展开兼容性硬约束）。

## 5. 测试暴露的 src 缺陷（域边界允许，仅缺陷点修复）

### 5.1 ItadHttp.cs:106 取消逃逸（FAIL1 根因）

- 现象：`ItadHttp_取消返回Cancelled` 抛 TaskCanceledException 逃逸（d3 fail)。
- 诊断（已删的临时 Diag Fact 证据 pr3_d8.txt):**.NET 8 `HttpClient.SendAsync` 入口不预检 ct**——已取消 token 下 stub handler 仍返回 200;取消信号在 `response.Content.ReadAsStringAsync(ct)`(原 :106，位于 try-catch **之外**）处浮现抛 TaskCanceledException,逃逸出 SendAsync。
- 修复：`swdm2/src/Swdm2.Steam/Prices/Itad/ItadHttp.cs:106` 将 ReadAsStringAsync 纳入 try-catch(OperationCanceledException→Fail(Cancelled))。取消语义闭环（SendAsync 与 ReadAsStringAsync 两处取消统一映射）。
- 影响评估：纯补充 catch 分支，无行为路径改动；既有错误码映射测试全绿。

### 5.2 PriceCache.cs:71-75 stale-while-revalidate 时序缺陷

- 现象：`Expired_ReturnsStaleValue_And_TriggersBackgroundRefresh` 断言旧值 36 失败，实得 42(DIAGP 证据 pr3_d8.txt: `stale.IsOk=True amount=42`)。
- 根因：`TriggerRefresh` 的 async local function 在工厂同步完成时**同步执行到完成**，在 `:74` 返回前覆盖 entry 快照，"过期=Ok(旧值）"（R-B 契约）被时序击穿。
- 修复：`swdm2/src/Swdm2.Steam/Prices/Cache/PriceCache.cs` stale 分支**先 `CloneSnapshot(stale.GetSnapshot())` 再派发刷新**。
- 影响评估：仅改变取值时序（旧值克隆提前），工厂调用次数、刷新语义、Clear/dispose 路径不变。

两处修改**未 commit**（队长统一窗口提交）。src 0-0 双门：pr3_buildsrc.txt(Swdm2.Steam 0警0错）+ pr3_build10.txt(tests 0警0错）。

## 6. 最终运行结果（任务④）

- 环境坑：沙箱 `dotnet test` testhost 崩溃 Win32Exception(5)=已知 SP-3 → 走 SteamTestsDriver 驱动模式（全程序集扫描）。
- driver exe 依赖 tests dll 副本：**tests 重编后必须 rebuild SteamTestsDriver.csproj**(d7 未重建跑出 88/4 子集假结果，已纠正）。
- TMP/TEMP 工作区化（绝对路径 `swdm2\.dtmp`),pwsh 原生捕获 `& dotnet ... 2>&1 | Out-File -Encoding Unicode`。
- **d9 终跑：pass=369 fail=7 skip=0 in 102239ms**。fail 全部 News 域（Diag8/NewsClientOnline×3/NewsClient×3),归 sn-news-fix3,本域零接触。
- Prices 域回归对照：d3 298/12(Prices 2 fail)→d9 369/7(Prices **0** fail)=FAIL1+FAIL2+新 43 测全部转绿，零回归。

## 7. 契约遵守

- R-A~R-D(sn09_review.md)/R-E~R-H(sn07_review.md) 未触碰：PriceError.None 确认已删（成功只走 Result.Ok）；测试断言均用 `Result.Value/Error`。
- Rate 标定值未重标定（60/5min、MaxPause=300s、news bucket=50ms 均沿用）。
- 密钥纪律：无明文 key;itad.key 路径只引用 `%LOCALAPPDATA%\SWDM\itad.key`;无在线测试新增（已有在线测在 News 域 *OnlineTests.cs 带 [Trait]）。
- PriceSnapshot 以 core 为真源（PriceSource.Itad 首字母大写 C2 契约，core 不改名，测试侧已对齐）。
- 构建：串行全局锁，每次编辑后 tests build 0-0;不 commit;未用 --no-build/--no-dependencies。

## 8. 环境教训（供后续任务书）

1. **driver dll 副本陷阱**：driver exe bin 下的 tests dll 不会随 tests csproj 构建更新，必须 rebuild driver 项目（或 dotnet run --project)。
2. **xUnit1030**:测试方法内禁 ConfigureAwait(false)（-warnaserror 下升 error)。
3. **PS5.1 + cmd /c %CD% 预处理 bug**：TMP 重定向必须绝对路径。
4. **glob/grep 工具本机 30s 超时**：换 bash(command)/Get-Content|Select-String。
