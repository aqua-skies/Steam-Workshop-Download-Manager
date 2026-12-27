# SWDM — Steam 工坊下载管理器

当前开发主线位于 `swdm2/`，采用 C#、WPF 和 .NET 8。SWDM 2.1 仍在开发与验收中，尚未完成签收或发布；源码修复、测试日志和真实 GUI 验收分别记录，不以历史测试通过代替当前版本验收。

- [2.1 完成度与验收矩阵](swdm2/docs/completion_2.1.md)
- [真实 GUI 验收记录](artifacts/acceptance-20261028/ACCEPTANCE.md)
- [Python 1.4.2 原 README 归档](docs/legacy/README_1.4.2.md)

## 构建与启动

需要 Windows 和 .NET 8 SDK（WPF 桌面开发支持）。在仓库根目录打开 PowerShell，执行：

```powershell
dotnet restore .\swdm2\Swdm2.sln
dotnet build .\swdm2\Swdm2.sln -c Debug --no-restore
dotnet run --project .\swdm2\src\Swdm2.App\Swdm2.App.csproj -c Debug --no-build
```

首次使用先选择游戏，再进入新闻、价格、工坊或本地库。下载依赖 SteamCMD 与实际网络及游戏权限；只有目标文件真实落盘并校验后才算下载成功。设置中的 SteamCMD 路径应指向本机实际的 `steamcmd.exe`。

## 测试

项目提供四个反射测试 driver。以下命令从仓库根目录运行：

```powershell
dotnet run --project .\swdm2\tests\CoreTestsDriver\CoreTestsDriver.csproj
dotnet run --project .\swdm2\tests\SteamTestsDriver\SteamTestsDriver.csproj
dotnet run --project .\swdm2\tests\DownloadsTestsDriver\DownloadsTestsDriver.csproj
dotnet run --project .\swdm2\tests\UiTestsDriver\UiTestsDriver.csproj
```

定向执行使用测试类型全名的 **prefix 位置参数**，例如：

```powershell
dotnet run --project .\swdm2\tests\CoreTestsDriver\CoreTestsDriver.csproj -- Swdm2.Core.Tests.Domain
```

不使用 `--filter`；driver 按类型全名的前缀匹配，空匹配不能视为通过。在线测试可能失败或产生 inconclusive，应保留原始结果。driver 的 UI 逻辑测试不能代替真实窗口中的鼠标、键盘、动画和文件落盘验收。构建与 driver 构建请串行执行，避免共享输出目录冲突。

## 本机配置与数据

价格渠道的 ITAD 密钥及兼容接口的 LLM 密钥由用户在本机设置中自行填写；LLM 还需填写接口地址和模型。仓库不提供可用密钥，不自动申请账号或密钥。秘密通过当前 Windows 用户的 DPAPI 凭据存储保存，不应放入提交、截图或日志。无密钥、断网或渠道失败不代表已获取真实价格。

安装版默认数据根目录是 `%APPDATA%\SWDM`，配置位于 `config.json`，凭据位于 `credentials.bin`，日志位于 `logs/`。

官方便携 ZIP 保留原布局解压即可：根目录包含 `.portable`、`Update.exe` 和 `current/`，无需手工创建标记。通过包内启动器或 `current/Swdm2.App.exe` 启动，配置、凭据和日志保存在 ZIP 根目录，升级替换 `current/` 时保留。

开发输出等平铺目录可另在应用可执行文件同目录创建空文件 `swdm2.portable`，下次启动便以该目录保存数据。便携凭据仍受 Windows 用户 DPAPI 约束，复制目录不保证跨用户或跨电脑解密。

旧 Python 版的 `portable.marker` 与当前 C# 版标记不同；旧版使用说明保存在归档中。请以当前源码和验收记录为准。

## 许可证

见 [LICENSE](LICENSE)。
