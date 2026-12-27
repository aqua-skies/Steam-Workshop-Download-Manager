# sysfeat 域 2.1 开发 subagent 任务书模板（必填条款）

> 生成：2026-10-09 13:48 · sysfeat-lead · 依据：captain 13:4x 指令（CS0246 团队停摆事故教训）+用户级硬约束
> 用法：sysfeat 域所有开发 subagent 派单时，任务书必须逐字包含下列全部条款（追加在任务正文之前/之后均可，但不得删减）。

## 一、原子化构建纪律（P0 · 最高优先）

1. **每一步编辑后立即 `dotnet build Swdm2.sln -warnaserror` 保持 0 警告 0 错误**——文件落盘即构建，不准积累多文件编辑再统一构建。
2. **引用与类落地顺序**：若新增类型引用（如新字段引用未写完的类），**要么一次写全类+声明+引用，要么先注释声明再写类**——禁止"声明在引用、类未落地"的半成品编译态留在仓库。
3. **禁止半成品停盘**：任何时刻中断（token 饱和/超时/失联）时，工作树必须保持可编译 0-0。若必须中途停手，先将未完成的引用注释掉并构建验证 0-0。
4. 构建报错当轮追因（工具报错即时处理纪律）：CS0246 假阳性第一嫌疑=wpftmp/bin/obj 陈旧，处置=`rmdir /s /q src\Swdm2.App\bin src\Swdm2.App\obj` 重建而非改代码；先 findstr+反射核实类是否存在再动代码。
5. 串行构建：跑构建前确认无其他域构建/复测占用 obj 锁（qa 复测窗口优先）。

## 二、交接无损纪律

任务书必须包含：完整任务背景、已做过的尝试与失败原因、文件路径（工作区=C:\Users\Lenovo\Desktop\程序设计\steam mod program）、验收判据（对照 swdm2/docs/process/takeover_2.1/sysfeat.md v0.2 §三）、构建纪律、历史决策与"为什么"。关键交付先落盘文件再发摘要。

## 三、验证口径（SP-3 沙箱驱动模式）

- 测试：`cmd /c "if not exist .dtmp mkdir .dtmp && set TMP=%CD%\.dtmp && set TEMP=%CD%\.dtmp && dotnet run --project tests/UiTestsDriver > out.txt 2>&1"`（workdir=swdm2）；命令一律 cmd /c 内部重定向（PS 级 > 写 UTF-16 致 read 判 binary）；超时≤120000ms；夜间禁 FlaUI。
- 构建：`cmd /c "dotnet build Swdm2.sln -warnaserror -p:NuGetAudit=false > build_x.txt 2>&1"` 必 0-0。**NU1900 offline 标准**（captain 2026-10-11 01:3x 广播）：nuget.org 本机不可达（直连+7897 双失败，dl-kernel 实测；restore 离线可行），不加 `-p:NuGetAudit=false` 会 NU1900 假失败污染 0-0 门；不折腾退避，等 captain 广播取消。
- 计数诚实：pass=反射计数（[Fact]+[Theory] 行数），不自洽须回执说明。

## 四、用户级硬约束（逐条遵守）

- 按键与设计有效性：每个按键/设计元素在每个页面真实有效+用户端测试，死按键禁止交付。
- 计划先行：按 sysfeat.md v0.2/DEV_PLAN_2.1 v1.1 计划执行，不扩大范围；偏离先报。
- 经验复验：参数类结论移植新栈须实测重标定，先问"能否更短/更小"。
- 设计对照：失败/空结果不得误读为不可行，网络失败标"待复验"。
- 迭代四要素：全量回归（含关联交互）+讨论组三原则+版本号+两轮复测。
- bug 归属制：修自己域的代码；越界问题上报不私改。
- 不 git commit（版本管理归 captain 统一）；零越界（禁碰 A 域文件 gui/steam/downloads/core 域源码+docs 域文档）。

## 五、本波次依据文档

- `swdm2/docs/process/takeover_2.1/sysfeat.md` v0.2 §三（S0.1 ConfigStore / S0.2 装配断链族四客户端验收判据）
- `swdm2/docs/process/takeover_2.1/raw/sysfeat_wave1_B.md`（服务层全景+行号证据）
- `swdm2/docs/plan_2.1/DEV_PLAN_2.1.md` v1.1（四支柱+八域任务表）

## 六、交付报告格式（自包含）

①改动文件清单（含行号）②接口最终签名③构建 0-0 证据+测试结果（新测计数+全量回归数字）④任何偏差或 discovered 缺口⑤若中断，当前工作树状态（必须 0-0 可编译）。
