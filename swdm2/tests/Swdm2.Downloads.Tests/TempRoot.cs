namespace Swdm2.Downloads.Tests;

/// <summary>
/// DL-9 测试基建：可写基目录注入点（根除系统 temp 依赖→沙箱 ACL 假红门族）。
/// 默认基目录=AppContext.BaseDirectory 下的 dltmp（驱动/测试宿主自身输出目录=进程必然可写；
/// 沙箱驱动进程对 %LOCALAPPDATA%\Temp 只写受限 ACL 的 UnauthorizedAccessException 假红根因被结构性消除）。
/// 环境变量 SWDM_DL_TEST_TEMP_ROOT 可覆盖基目录（调试/复现旧系统 temp 行为的通道）。
/// 演进：v0=Path.GetTempPath()（系统 temp，ACL 门根因）；v1=本类（详见 docs/process/wave_2.1/dl-9-design.md）。
/// 本类仅测试侧使用，产品 src 零接触。
/// </summary>
public static class TempRoot
{
    private static readonly string s_root = Initialize();

    /// <summary>可写基目录（构造时已保证存在）。</summary>
    public static string Root => s_root;

    /// <summary>基目录下创建唯一子目录（prefix+GUID），返回全路径。</summary>
    public static string NewDir(string prefix)
    {
        var dir = Path.Combine(s_root, prefix + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>基目录下唯一子目录中的文件全路径（父目录自动创建）。</summary>
    public static string NewFilePath(string prefix, string name)
        => Path.Combine(NewDir(prefix), name);

    private static string Initialize()
    {
        var overrideRoot = Environment.GetEnvironmentVariable("SWDM_DL_TEST_TEMP_ROOT");
        var root = string.IsNullOrEmpty(overrideRoot)
            ? Path.Combine(AppContext.BaseDirectory, "dltmp")
            : overrideRoot;
        Directory.CreateDirectory(root);
        return root;
    }
}
