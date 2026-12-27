using System.Globalization;
using Swdm2.Core.Domain;

namespace Swdm2.Core.Paths;

/// <summary>
/// 路径服务实现（C3/C1：构造时确定 Root 与 Mode，getter 纯函数、无锁、无 I/O）。
/// 检测规则（启动时一次）：
/// 1. 显式覆盖（自定义 Root/测试注入）优先；
/// 2. exe 同级存在便携标记文件 <c>swdm2.portable</c> → Portable；
/// 3. 标准 Velopack portable 根标记与 current 布局完整 → Portable，数据置于 current 外；
/// 4. 其余 → Installed（Velopack 安装位置可迁移，数据独立于 exe）。
/// </summary>
public sealed class PathService : IPathService
{
    private const string PortableMarkerFileName = "swdm2.portable";
    private const string AppFolderName = "SWDM";

    /// <summary>Root（绝对路径，尾部分隔符已去除）。构造时锁定（C3）。</summary>
    public string Root { get; }

    public PathMode Mode { get; }

    public string SteamCmdDirectory { get; }

    public string LogDirectory => Path.Combine(Root, "logs");

    public string ConfigFile => Path.Combine(Root, "config.json");

    /// <summary>凭据文件：<c>&lt;Root&gt;/credentials.bin</c>（DPAPI 密文，D1.4）。</summary>
    public string CredentialsFile => Path.Combine(Root, "credentials.bin");

    public PathService(PathMode mode, string? rootOverride = null, string? steamCmdDirectoryOverride = null)
    {
        Mode = mode;
        Root = NormalizeRoot(rootOverride ?? GetDefaultRoot(mode));
        SteamCmdDirectory = string.IsNullOrWhiteSpace(steamCmdDirectoryOverride)
            ? Path.Combine(Root, "steamcmd") : NormalizeRoot(steamCmdDirectoryOverride);
    }

    /// <summary>按 flat 标记或完整 Velopack portable 布局自动检测（App 启动入口）。</summary>
    public static PathService Detect(string? rootOverride = null)
        => DetectAt(AppContext.BaseDirectory, rootOverride);

    internal static PathService DetectAt(string executableDirectory, string? rootOverride = null)
    {
        if (rootOverride is not null)
            return new PathService(PathMode.Portable, rootOverride);

        var exeDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(executableDirectory));
        if (File.Exists(Path.Combine(exeDir, PortableMarkerFileName)))
            return new PathService(PathMode.Portable, exeDir);

        var parent = Directory.GetParent(exeDir)?.FullName;
        if (string.Equals(Path.GetFileName(exeDir), "current", StringComparison.OrdinalIgnoreCase)
            && File.Exists(Path.Combine(exeDir, "sq.version"))
            && parent is not null
            && File.Exists(Path.Combine(parent, ".portable"))
            && File.Exists(Path.Combine(parent, "Update.exe")))
            return new PathService(PathMode.Portable, parent);

        return new PathService(PathMode.Installed);
    }

    public string WorkshopContent(AppId app)
        => Path.Combine(SteamCmdDirectory, "steamapps", "workshop", "content",
                        app.Value.ToString(CultureInfo.InvariantCulture));

    public string DownloadStaging(DownloadTaskId taskId)
        => Path.Combine(Root, "downloads", "staging",
                        taskId.Value.ToString("N", CultureInfo.InvariantCulture));

    /// <summary>启动期一次性创建标准目录。幂等（已存在不抛异常）。</summary>
    public void EnsureDirectories()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(SteamCmdDirectory);
        Directory.CreateDirectory(Path.Combine(Root, "downloads", "staging"));
        Directory.CreateDirectory(LogDirectory);
    }

    private static string GetDefaultRoot(PathMode mode) => mode switch
    {
        PathMode.Portable => AppContext.BaseDirectory, // Explicit constructor defaults to flat layout; Detect supplies the ZIP root.
        PathMode.Installed => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolderName),
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };

    /// <summary>绝对化 + 去尾部分隔符（验收判据：路径全部绝对化）。</summary>
    private static string NormalizeRoot(string root)
        => Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
