# 10-11 上午 10:00-11:00 Ui 全量基线白天窗 qa 执行 SOP

> captain 2026-10-11 04:05 批准口径。作者=qa-lead-v2。执行人=qa 白天窗 subagent 组（派单时 prompt 注入本 SOP 关键条款）。

## 1. 窗口与口径

- 窗口=今日（10-11）10:00-11:00，串行执行（obj 锁竞争教训），单一 dotnet 构建许可
- 口径=**UiTestsDriver 全量 255**（233 既有+M5 22 新），**M5+M-IA1+M-IA2 合并一次跑**（合并首选）
- 10:00 fallback=M4/M-IA1 基线先行+**工作树态标注**（若 M-IA2 日间门未收/合并未就绪）
- 此窗只跑全量基线；M-IA2 日间门（球体→GameHub 过场=读图等级3+几何量化等级5+物理输入等级4）另排，不占此窗

## 2. 三要素落实

1. 用户在场桌面会话（真桌面，非沙箱 headless）
2. 真鼠标键盘（R1 对齐）
3. 多重稳定轮：连续 2 轮 255 全绿才过；EXIT=-1 间歇（网络/限流）单列不计 fail 但须复测

## 3. 构建与环境纪律（执行组必守）

- 构建门 `dotnet build -warnaserror -p:NuGetAudit=false -nowarn:NU1900`（NU1900 双保险=nuget.org 不可达；Rebuild 清 obj 丢审计缓存触发假败→禁 Rebuild）
- 全局串行锁（.buildtmp 父级）；本机 shell=PS5.1：`&`/`&&` 非法、`2>nul` 设备坑、`>` UTF-16 坑→pwsh 原生捕获 `& dotnet 2>&1 | Out-String`+`Set-Content -Encoding Unicode`+绝对路径
- 输出重定向 TMP 必须绝对路径（%CD% 预处理 bug）
- TestScratch/TempRoot 工作区化（env SWDM2_TEST_TMP=工作区 .dtmp/ui-scratch）=SP-3 沙箱 %LOCALAPPDATA%\Temp 只读 ACL 假红根治
- 禁 dotnet run --no-build（复用旧 dll 假绿；tests 重编后必须 rebuild driver csproj）
- driver exe dll 副本陷阱=tests 重编后必须 rebuild driver csproj

## 4. 新测约束

- 仅 [Fact]/[Theory]+InlineData（StaFact 2.1.7 无 WpfInlineData；裸 Theory 撞 xUnit 双义 CS0433）
- 测试方法内禁 ConfigureAwait(false)（xUnit1030 升 error）

## 5. 判死 SOP 三通道（subagent prompt 必传导）

出僵=src+bin dll+.dtmp 痕迹三通道+leader 补验+≥90min 报告容忍（B3 教训=MSB1009 单文件错误不代表全程零成果，先穷尽正反输出文件）

## 6. 证据落盘

- 驱动输出=swdm2/ui_full_2.1_<批次>.txt（pass/fail 计数+mtime 截图）
- 异常 EXIT=-1/FAIL 逐条列+复测记录
- 完成后报 qa-lead-v2 汇总（旧基线对照=Core 118/0+Downloads 114/0+Steam 357/3+动画门 51/0+ZZ 10/0+死钮 2/0）

## 7. 依赖链（执行前置）

- M5 合并就绪（gui 广播 0-0）
- A3 死钮两族修复（sysfeat，判死线 A2 终门后 3.5h≈07:0x）
- M-IA2 结算（六族夜间门已绿 49/0；日间门另排）
- 重置钮 AutomationId（gui，M-IA2 结算后补，白天窗前到位）
