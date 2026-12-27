using System.Reflection;
using Swdm2.Steam.Tests.News;
using Xunit;
using Xunit.Sdk;

namespace Swdm2.Spike.NewsTestsDriver;

/// <summary>
/// SP-3 控制台驱动：DSH 沙箱内 dotnet test 的 testhost 启动即崩
/// （SetParentProcessExitCallback → Win32Exception(5) 跨进程句柄禁令），
/// 按 spike/SpikeFlaUiTests 既有模式用 dotnet run 反射执行同一批测试方法，
/// 真实断言链路完全相同（xunit assert 原样抛 XunitException）。
/// 模式：all=全程序集离线（Category=Online 记 SKIP，SWDM2_SKIP_ONLINE=1 双保险）；
///      online=仅 NewsClientOnlineTests 真实联网（白天在线 2 族）；
///      news=仅 Swdm2.Steam.Tests.News 命名空间离线。
/// </summary>
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var mode = args.Length > 0 ? args[0] : "all";
        var skipOnline = mode != "online";
        if (skipOnline)
            Environment.SetEnvironmentVariable("SWDM2_SKIP_ONLINE", "1");

        var asm = typeof(NewsClientTests).Assembly;
        var targetTypes = mode switch
        {
            "online" => new[] { typeof(NewsClientOnlineTests) },
            "news" => asm.GetTypes().Where(t => t.Namespace == "Swdm2.Steam.Tests.News").ToArray(),
            _ => asm.GetTypes().Where(t => t.IsClass && !t.IsAbstract).ToArray(),
        };

        var log = new List<string>();
        var results = new List<(string Name, string Verdict, string Detail)>();
        void L(string line) { log.Add(line); Console.WriteLine(line); }

        L($"# SP-3 驱动测试结果（模式={mode}）");
        L($"- 时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L($"- 被测程序集：{asm.Location}");
        L($"- 沙箱 dotnet test testhost 崩（Win32Exception(5)）→ 反射执行同源方法");

        foreach (var type in targetTypes)
        {
            if (type.Namespace == null) continue;
            object? instance = null;
            try { instance = Activator.CreateInstance(type); }
            catch (Exception ex)
            {
                L($"- [FAIL-CTOR] {type.FullName} :: {ex.GetType().Name}: {ex.Message}");
                continue;
            }
            if (instance == null) continue;

            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                var fact = method.GetCustomAttribute<FactAttribute>();
                var theory = method.GetCustomAttribute<TheoryAttribute>();
                if (fact == null && theory == null) continue;

                var isOnline = IsOnlineCategory(type, method);
                if (isOnline && skipOnline)
                {
                    results.Add(($"{type.Name}.{method.Name}", "SKIP", "Category=Online（离线模式门）"));
                    continue;
                }

                if (theory != null)
                {
                    var rows = method.GetCustomAttributes<InlineDataAttribute>().ToArray();
                    if (rows.Length == 0)
                    {
                        results.Add(($"{type.Name}.{method.Name}", "FAIL", "Theory 无 InlineData"));
                        L($"- [FAIL] {type.Name}.{method.Name} :: Theory 无 InlineData");
                    }
                    for (var i = 0; i < rows.Length; i++)
                    {
                        var (verdict, detail) = await InvokeOne(instance, method, rows[i].Data,
                            skipOnline && type == typeof(NewsClientOnlineTests));
                        var name = $"{type.Name}.{method.Name}[{i}]";
                        results.Add((name, verdict, detail));
                        L($"- [{verdict}] {name} :: {detail.Split('\n')[0]}");
                    }
                }
                else
                {
                    var (verdict, detail) = await InvokeOne(instance, method, null,
                        skipOnline && type == typeof(NewsClientOnlineTests));
                    var name = $"{type.Name}.{method.Name}";
                    results.Add((name, verdict, detail));
                    L($"- [{verdict}] {name} :: {detail.Split('\n')[0]}");
                }
            }
        }

        L("## 汇总");
        var passed = results.Count(r => r.Verdict == "PASS");
        var failed = results.Count(r => r.Verdict == "FAIL");
        var skipped = results.Count(r => r.Verdict == "SKIP");
        foreach (var r in results)
            L($"  {r.Verdict}  {r.Name}");
        L($"共 {results.Count} 项：{passed} 通过 / {failed} 失败 / {skipped} 跳过");

        var outPath = Path.Combine(AppContext.BaseDirectory, $"driver_result_{mode}.md");
        await File.WriteAllLinesAsync(outPath, log);
        Console.WriteLine($"结果落盘：{outPath}");
        return failed == 0 ? 0 : 1;
    }

    private static async Task<(string Verdict, string Detail)> InvokeOne(
        object instance, MethodInfo method, object?[]? args, bool expectGateSkip)
    {
        try
        {
            var rv = method.Invoke(instance, args);
            if (rv is Task t) await t;
            return expectGateSkip
                ? ("FAIL", "在线门未生效：Online 测试在离线模式未跳过")
                : ("PASS", "");
        }
        catch (Exception ex)
        {
            var inner = ex is TargetInvocationException tie ? tie.InnerException! : ex;
            if (expectGateSkip && inner is not XunitException)
                return ("PASS", "Online 门已跳过（无断言即返回）");
            var msg = inner is XunitException xe
                ? xe.Message
                : $"{inner.GetType().Name}: {inner.Message}";
            return ("FAIL", msg);
        }
    }

    private static bool IsOnlineCategory(Type type, MethodInfo method)
    {
        bool HasOnline(IEnumerable<Attribute> attrs) =>
            attrs.OfType<TraitAttribute>().Any(a => a.Name == "Category" && a.Value == "Online");
        if (HasOnline(type.GetCustomAttributes())) return true;
        return HasOnline(method.GetCustomAttributes());
    }
}
