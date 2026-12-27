using System;
using System.IO;

namespace Swdm2.UiTests;

/// <summary>
/// 测试 scratch 根解析（sysfeat B4 交付物，2026-10-10）。
/// 根因背景：系统 %TEMP% 在本机 DSH harness 沙箱内对非 shell 进程的目录创建返回
/// ERROR_ACCESS_DENIED（.NET 层 UnauthorizedAccessException；级联出
/// DirectoryNotFoundException），令一切以 <c>Path.GetTempPath()</c> 为 scratch 的测试
/// 随人工 TMP/TEMP 重定向口径摇摆——B2 八条 FAIL-SHOT 中七条
/// （ConfigStore×5、WorkshopBrowseD9×1、Redacting File_Pipeline×1）即此根因，
/// B3 亦因未做重定向而复现失败后被 kill。SP-3 纪律要求 runner 重定向 TMP/TEMP 到
/// .dtmp，但纯人工口径两任踩坑，故把口径固化进代码。
/// 语义：仅替换 scratch 位置；不断言、不改被测逻辑（ConfigStore 与
/// DefaultGameService 产品代码经静态+运行时双核实零缺陷）。
/// 解析顺序：环境变量 SWDM2_TEST_TMP（显式指定，须可写）→
/// 工作区 .dtmp\ui-scratch（.gitignore 已覆盖 .dtmp/，BaseDirectory 上溯五级=swdm2 根）。
/// </summary>
internal static class TestScratch
{
    private static readonly Lazy<string> s_root = new(ResolveRoot);

    /// <summary>scratch 根（首次访问时创建并缓存）。</summary>
    public static string Root => s_root.Value;

    /// <summary>在 scratch 根下建唯一子目录并返回全路径（调用方按原清理语义自洁）。</summary>
    public static string NewDir(string prefix)
    {
        var dir = Path.Combine(Root, prefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static string ResolveRoot()
    {
        var env = Environment.GetEnvironmentVariable("SWDM2_TEST_TMP");
        if (!string.IsNullOrWhiteSpace(env))
        {
            var full = Path.GetFullPath(env);
            Directory.CreateDirectory(full);
            return full;
        }

        // 与 UiTestsDriver Program.cs 的 artifactsDir 同构（BaseDirectory 上溯五级=工作区根）
        var fallback = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".dtmp", "ui-scratch"));
        Directory.CreateDirectory(fallback);
        return fallback;
    }
}
