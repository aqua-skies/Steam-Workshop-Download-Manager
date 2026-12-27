# SWDM 2.0 打包规格（D6.1 · t58 · Velopack)

> 对标 1.x 交付链（PyInstaller 48.3MB）；2.0 = Velopack（vpk pack) + .NET 8。
> 版本同源：`swdm2/Directory.Build.props`（C4 版本号双端同步纪律——程序 Assembly + Velopack 包 + Release 三处同源）。
> 【状态标注 · 2026-10-09 docs-lead】当前规范（2.0 打包基线有效）· 2.1 开发期计划/任务以 `swdm2/docs/plan_2.1/DEV_PLAN_2.1.md` **v1.1**（captain 已认可）为准 · 2.1 发布门（三同步 props→CHANGELOG→tag=2.1.0）见 DEV_PLAN §7 · 版本对账=本头部 vs `swdm2/Directory.Build.props`（现 2.0.2 · 2.1 目标 2.1.0）

> **2026-11-02 准备阶段更新**：修订本地打包脚本和操作说明；本次未执行 publish、pack、安装或上传，未提升 `Directory.Build.props` 的产品版本。下述脚本行为需要后续统一构建和产物验证，历史 t58 记录不代表当前 2.1 验收已通过。

## 1. 分发形态裁决：SelfContained（自包含）

| 项 | SelfContained | FrameworkDependent | 裁决 |
|---|---|---|---|
| 用户机前置 | 无（装完即用） | 需 .NET 8 Desktop Runtime x64 | **SelfContained** |
| 体积 | ~150-170MB | ~10-20MB | 体积劣势明确接受 |
| 风险 | 无运行时缺失投诉 | WPF 桌面运行时缺失=黑屏崩（1.x PySide6 同理由自带运行时） | FD 用户教育成本高 |

**依据（用户 2026-10-02 产品优先级原则）**：用户体验优先于安装包体积——1.x 安装包 48.3MB 已含完整 Python 运行时且零运行时投诉；不为压缩体积牺牲"装完即用"。**不裁剪**（`PublishTrimmed=false`):WPF 反射 + SteamKit2 + XAML 资源裁剪兼容风险 > 体积收益（1.x 同样未裁）。

## 2. vpk 工具链记录（本机实证，t58)

- `dotnet tool install -g velopack` **本机阻断**（SDK 8.0.425）：NuGet 下载成功（83ms)但 `ToolPackageInstance` 枚举 `.store\velopack\1.2.161\velopack\1.2.161\tools` 抛 `DirectoryNotFoundException`，自/自定义路径均复现 → **SDK 工具安装器路径枚举 bug**，非网络问题（设计对照纪律：网络可达已证，不误读为不可行）。
- 工具身份：`velopack` NuGet id = 运行时库；vpk **工具** id = `vpk`。历史使用 nupkg 解包工具：
  `https://api.nuget.org/v3-flatcontainer/vpk/1.2.161/vpk.1.2.161.nupkg` → `tools/net8.0/any/vpk.dll` → `dotnet vpk.dll pack ...`
  （版本与架构契约 `Velopack 1.2.161` 一致）。脚本要求预先存在的 `vpk.dll`，不下载或安装工具；通过文件元数据验证工具及发布载荷中的 `Velopack.dll` 为 `1.2.161`，允许同版本构建元数据。
- 默认查找 `swdm2/.dtmp/vpk/ext2/tools/net8.0/any/vpk.dll`，可用 `-VpkDll` 指定其它已有位置；缺失或版本不符在 publish 前终止。最初准备阶段未在默认位置或本机 vpk NuGet 缓存发现工具 DLL；后续验收使用 artifacts/tooling 下已核对版本的工具。
- 代理沿用调用者现有 `HTTP_PROXY` / `HTTPS_PROXY`；脚本不写死代理地址，也不覆盖这些环境变量。`TMP` / `TEMP` 仅在本次调用期间指向独立 staging，退出时恢复。

## 3. 打包命令（scripts/pack-velopack.ps1)

下列命令供后续本地产物验证使用，执行后会真正构建和打包。默认 workspace 根为脚本目录的上两级，可从任意工作目录调用；相对参数路径统一按 workspace 根解析。

```powershell
# 在 workspace 根执行；版本读取 swdm2/Directory.Build.props，2.1 候选为 2.1.0。
.\swdm2\scripts\pack-velopack.ps1

# 指定已有的 vpk 1.2.161 工具及本地输出根；输出根必须位于 workspace/artifacts 内。
.\swdm2\scripts\pack-velopack.ps1 `
    -VpkDll 'C:\tools\vpk-1.2.161\tools\net8.0\any\vpk.dll' `
    -OutputRoot 'artifacts\local-packages'
```

- `-RepoRoot` 指向含 `swdm2` 的 workspace 根。源项目、props、输出根及生成目录均绝对化；写目标限于该 workspace 的 `artifacts` 子树，并拒绝经过目录联接或符号链接的目标。显式 `-VpkDll` 是可在 workspace 外的只读工具输入。
- 每次都从当前源执行 `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false`；使用 `.NET 8 --artifacts-path` 将各项目 bin/obj 隔离到本次 staging，绝不复用旧 `publish-050/060` 或其它既有发布目录。
- 输出为 `<OutputRoot>/Swdm2-<version>-<channel>-<UTC>-<GUID>/`，其中 `staging/publish` 是唯一包载荷，`staging/build` / `staging/tmp` 是本次构建和临时目录，`packages` 是本次 Velopack 产物；旧产物不删除、不覆盖。失败目录也保留供诊断。
- 版本 `major.minor.patch[-prerelease]` 可显式用 `-Version` 覆盖，仅用于本次构建；脚本不改产品 props。构建同时设置 `Version` / `InformationalVersion` 及 `AssemblyVersion` / `FileVersion`，后两者为 `major.minor.patch.0`。打包前核对主 EXE 和全部 `Swdm2.*.dll` 的文件/产品版本、程序集版本，并验证自包含运行时必需文件；不符即停止。版本和产品程序集 SHA256 记录在本次 `package-verification.json`。
- 载荷扫描拒绝 `config.json`、凭据、缓存、日志、下载数据、便携标记（含 `swdm2.portable` / `portable.marker`）、测试程序集/运行器、源码与调试文件；不删除或搬运这些文件来掩盖污染。只保留产品默认值 `appsettings.json`，发布时关闭 PDB。
- 打包使用现有 `vpk pack --packId Swdm2 --packVersion <version> --packDir <本次publish> --mainExe Swdm2.App.exe --channel win --delta none --outputDir <本次packages>`。使用全量包，不生成 delta；产物包括安装器、全量包、便携 ZIP 与该通道索引，实际文件名以本次输出为准。
- `-Baseline` 仅将通道改为 `win-baseline`，仍使用当前源码和上述版本校验；它不会恢复历史源码，不得据此声称是真实历史基线。升级验证应使用已保存的真实旧版产物。
- **不签名**：无代码签名证书 → SmartScreen 首次拦截告知（架构 D6.3 内置提示卡留"取得证书即移除"活口；决策 10 同构）。

### 准备、本地验证与正式发布的界限

### 只读版本三同步预检（check-release-version.ps1）

从任意目录调用；默认 `RepoRoot` 为脚本上两级的 workspace 根，显式相对路径也按该默认根解析。支持 Windows PowerShell 5.1 和 PowerShell 7：

```powershell
# 审计：逐项报告真实结果，可能输出 NotReady，但退出码仍为 0。
.\swdm2\scripts\check-release-version.ps1 -Mode Audit

# 发布版本门：任何一项失败均退出 1；默认目标为 2.1.0。
.\swdm2\scripts\check-release-version.ps1 -Mode Release -ExpectedVersion '2.1.0'
```

脚本检查 `swdm2/Directory.Build.props` 的唯一 `Version`、`AssemblyVersion`、`FileVersion`，分别要求目标版本和目标版本加 `.0`；核对 `swdm2/CHANGELOG.md` 的精确二级版本标题；读取当前 HEAD、本地 `v<目标版本>` tag（包括 annotated tag 指向的 commit），要求 tag 与 HEAD 一致。另要求索引及工作树干净，包含未跟踪文件和子模块改动，不包含 Git 忽略文件。缺仓库、缺 HEAD、缺 tag 或任何读取失败均显式失败，不会按通过处理。

`VersionGuard: Ready/NotReady` **仅表示版本预检结果**。Audit 退出成功不等于发布就绪；即使本版本门为 Ready，也不证明功能、GUI、两轮回归、打包、安装升级或完整发布门通过。当前产品仍为 2.0.2，默认 2.1.0 预检应报告 NotReady，脚本不会为使检查通过而修改版本或修复 dirty 工作树。

该脚本只读取上述版本文件及必要 Git 状态，不读取凭据、配置或 Git 日志，不输出变更文件路径；不会修改源文件、创建 commit/tag、fetch、publish、构建、联网、操作 GUI 或关机。运行检查本身不会生成报告文件。正式发布仍需完成下面的独立验收。

### 后续验证界限

本轮只准备脚本与文档。之后统一验证需要实际 publish + pack，核对 `package-verification.json`、包清单和各产物内容；脚本语法通过不等于安装包已经验证。即使本地打包成功，脚本也不会启动安装器、安装应用、创建 tag、上传产物或修改更新源。

正式 2.1 发布还须按既有发布门完成版本/CHANGELOG/tag 同步、签名策略、安装和升级路径验证，随后再执行正式发布操作。当前 props 的 2.0.2 不因目标版本为 2.1 而自动提升；显式传入其它版本生成的测试产物也不是正式发布。

## 4. 安装与升级路径验证

- **首次安装**：后续独立验证中交互运行本次安装器，检查 `%LOCALAPPDATA%\Swdm2\`、StartMenu 快捷方式和实际程序版本；本地打包脚本不会执行安装，准备阶段也不静默安装。
- **升级**：使用真实旧版产物与新产物，通过 UpdateManager / 对应通道的 releases feed 验证升级及版本翻转。禁止将覆盖运行另一版 `Setup.exe /S` 当作已验证的升级路径，历史 t58 已记录其静默取消行为。
- **自动更新（UpdateManager)**：D6.3 范围（VelopackApp.Build().Run() 钩子 + releases feed + SmartScreen 提示卡），本任务仅验安装器级路径。
- **沙箱限制诚实标注（ENV-DOWNGRADE)**：沙箱无双桌面会话时，安装/启动以进程级与文件级断言替代桌面可视实测（WPF 无消息泵同 FlaUI 输入族基线），实测条款写交付回执。

## 5. 运行时依赖保留清单（产品优先级原则）

- steamcmd 可执行（兜底 provider 链 D4.4)：运行时按需下载落盘，不进包（包内只放引导）；**体积不受裁剪约束**（决策 10)。
- WPF-UI 4.3.0 / SteamKit2 3.4.0 / Serilog / MSDI:全部随 self-contained 发布保留。
- appsettings.json 随 `CopyToOutputDirectory=PreserveNewest` 入包。

## 6. t58 实测记录（2026-10-03,沙箱）

**已验证**：
- 打包全链：publish(175.2MB,272 files) → vpk pack → artifacts:`Swdm2-win-Setup.exe`(81.4MB)+full.nupkg(74.2MB)+Portable.zip(74.2MB)+RELEASES/releases.win.json(SHA256 索引）。
- **首次安装实测**:`Setup.exe /S`（须从**纯 ASCII 路径**执行）→ 落 `%LOCALAPPDATA%\Swdm2`(current/+packages/+Update.exe+`SWDM 2.0...exe`)+开始菜单快捷方式 `SWDM 2.0 - Steam Workshop Download Manager.lnk`;app 程序集版本=发布版本号。
- **同通道两版打包**：0.5.0→0.6.0 同 channel(win) 顺序打包，releases 索引双版本 SHA256 齐备（升级源就绪）。

**沙箱限制（ENV-DOWNGRADE 诚实标注）**：
- **CJK 路径触发 os error 5**:Setup.exe 放含 CJK（`程序设计`）路径下执行=安装目录判定阶段 `PermissionDenied` 重试至失败；复制到 ASCII 路径（`C:\swdm58\Setup.exe`)即过。**根因=Velopack 安装器对 CJK 路径的访问被拒**（交互探测 LOCALAPPDATA/注册表/StartMenu 均可写=非权限问题本身）→ 桌面用户从下载目录（通常 CJK 路径）双击 Setup 可能同症；**缓解=发布时随附 ASCII 路径安装指引或自动拷贝到 ASCII 临时目录再拉起**（D7 发布流程前置条件）。
- **0.6.0 Setup 覆盖安装 0.5.0**:`Directory already exists, and user cancelled overwrite`(silent 自动取消）= Velopack 设计行为，覆盖安装非升级路径；正式升级走 UpdateManager(releases feed)+`VelopackApp.Build().Run()` 钩子（已在 App.OnStartup 最开头接线，t58)——**自动更新检查 UI/releases 托管=D6.3** 范围（GitHub Releases + 未签名 SmartScreen 提示卡）。
- **zstd 增量 delta 失败**:`Creating delta 0.5.0 -> 0.6.0` 对 `Swdm2.App.deps.json` 等文件 `Failed to create zstd diff`(StdErr 空；vpk 1.2.161+本机）→ 采取 vpk 建议 `--delta none`（脚本默认）=全量包升级；增量包大小不受体积约束（决策 10）保留，zstd 问题标为弯路嫌疑待复验（换网络/换机）。
- 桌面会话实测：沙箱无双桌面 → 已安装 App 无法做首次运行可视实测；落盘+版本+快捷方式+Update.exe 存在性为文件级证据（同 FlaUI 输入族基线 ENV-DOWNGRADE 条款，桌面复跑条款由 D7 发布门承担）。

**历史基线包注记**：t58 的 0.5.0 基线由当时源码 `-p:Version=0.5.0` 重打，FileVersion 曾残留 0.6.0.0，仅作升级路径模拟。修订脚本会同步设置并核验实际版本，不接受这种版本不一致的载荷；该历史记录也不证明当前 2.1 的打包或升级状态。
