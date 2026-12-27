using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Swdm2.App.Games;
using Swdm2.App.Navigation;
using Swdm2.Core.Domain;
using Xunit;

namespace Swdm2.UiTests.Tests.Guard;

/// <summary>
/// G-IA M-IA4 §2.4 NoSecondCurrentGame 守护测试（g_ia_plan §2.4)：
/// GUI 层禁止自持第二份"当前游戏"状态——除授权单一持有人
/// <see cref="DefaultGameService"/>（MainShellViewModel.cs:119 单例实例化，
/// browse/sphere/settings 只读订阅）外，无其他可变成员持有
/// AppId/CurrentGameContext/BoundGame/GameInfo 的"Current"语义状态；
/// GameId 只作参数出现（构造初始化器或方法参数）。
/// <para>三轴守护（编译期 + 运行期反射 + 源码 grep 双保险）：</para>
/// <list type="number">
/// <item><b>G1 反射·Current 语义</b>：扫 Swdm2.App 全程序集实例成员，
/// 名字含 "Current" 且类型为游戏类型 ⇒ 恰好 = <see cref="DefaultGameService.Current"/>
/// （ThemeService.Current=SwdmTheme、ConnectivityStateService.Current=字典、
/// ModDetailPageViewModel.CurrentId=PublishedFileId 均因类型过滤自然落网外）。</item>
/// <item><b>G2 反射·GameId 参数化</b>：公开可变（set，init-only 除外）的 AppId
/// 成员 ⇒ 禁止（init-only=构造时参数化，合规；方法参数赋值的私有字段=参数化范式，
/// 由 G3 文本级覆盖）。</item>
/// <item><b>G3 源码 grep</b>：BaseDirectory 向上走找 src/Swdm2.App（UiTests/driver
/// 两 bin 布局均可及），正则扫 Current 游戏型声明（DefaultGameService.cs 白名单）
/// 与 public set 的 AppId 声明。</item>
/// </list>
/// <para>编译期轴（既有类型系统不变量，等级 1 证据）：<see cref="CurrentGameContext"/>
/// sealed record 全 get-only（C3 交付——with 无法改写，切换=新建实例）；
/// <see cref="AppId"/> ctor 校验 value&gt;0（C5-1 交付——非法 GameId 不可能持有）。
/// 类型系统使"第二持有人"即使出现也无法修改会话快照，本测试把"是否出现"钉死。</para>
/// <para>守护契约=结构级断言：新增违约=测试红（先报 captain 裁决，不许为求绿
/// 私扩白名单——开工令纪律）。</para>
/// </summary>
public sealed class NoSecondCurrentGameGuardTests
{
    /// <summary>"当前游戏"语义类型集（含可空形态）。</summary>
    private static readonly HashSet<string> GameTypes = new[]
    {
        "AppId", "CurrentGameContext", "BoundGame", "GameInfo"
    }.SelectMany(t => new[] { t, t + "`1" }).ToHashSet();

    /// <summary>G1：Current 命名的游戏成员白名单=授权单一持有人。</summary>
    private static readonly string AuthorizedCurrentHolder =
        $"{typeof(DefaultGameService).FullName}.{nameof(DefaultGameService.Current)}";

    /// <summary>G3：Current 游戏声明白名单文件（授权持有人所在文件）。</summary>
    private static readonly string AuthorizedCurrentHolderFile =
        Path.GetFileName(typeof(DefaultGameService).Assembly.Location)
            .Replace(".dll", ".cs"); // DefaultGameService.cs（源码白名单口径）

    /// <summary>
    /// G1 反射：Current 命名的游戏类型实例成员全集=恰好授权单一持有人。
    /// </summary>
    [WpfFact]
    public void Current_Named_Game_Members_Only_On_Authorized_Holder()
    {
        var hits = new List<string>();
        foreach (var type in typeof(PageNavigationService).Assembly.GetTypes())
        {
            const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            IEnumerable<MemberInfo> members = type.GetFields(Instance).Cast<MemberInfo>();
            members = members.Concat(type.GetProperties(Instance));
            foreach (var m in members)
            {
                if (!m.Name.Contains("Current", StringComparison.OrdinalIgnoreCase))
                    continue;
                var memberType = m is FieldInfo f ? f.FieldType
                    : ((PropertyInfo)m).PropertyType;
                if (!IsGameType(memberType))
                    continue;
                if (IsCompilerGenerated(m))
                    continue; // 自动属性后备字段 <X>k__BackingField=所计属性自身的存储，非第二持有人
                hits.Add($"{type.FullName}.{m.Name}");
            }
        }
        Assert.True(hits.Count == 1 && hits[0] == AuthorizedCurrentHolder,
            $"NoSecondCurrentGame 违约（Current 游戏成员应恰=授权单一持有人，"
            + $"实得 [{string.Join("; ", hits)}]；新增违约先报 captain 裁决，禁止私扩白名单）");
    }

    /// <summary>
    /// G2 反射：公开可变（set 非 init-only)的 AppId 成员=禁止（GameId 仅作参数）。
    /// init-only=构造初始化器参数化（合规范式：factory 闭包
    /// `new GameHubPage { GameId = ... }`)。
    /// </summary>
    [WpfFact]
    public void Public_Mutable_AppId_Members_Forbidden()
    {
        var hits = new List<string>();
        foreach (var type in typeof(PageNavigationService).Assembly.GetTypes())
        {
            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!IsAppId(prop.PropertyType))
                    continue;
                var setter = prop.GetSetMethod(nonPublic: true);
                if (setter is null)
                    continue; // get-only=不可变参数化（分区页 ctor 赋值范式）
                if (IsInitOnly(prop))
                    continue; // init-only=构造时参数化（合规）
                hits.Add($"{type.FullName}.{prop.Name}{{set;}}");
            }
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (IsAppId(field.FieldType))
                    if (!IsCompilerGenerated(field))
                        hits.Add($"{type.FullName}.{field.Name}（public 字段）");
            }
        }
        Assert.Empty(hits);
    }

    /// <summary>
    /// G3 源码 grep 双保险：文本级扫 Current 游戏声明（DefaultGameService.cs 白名单）
    /// + public set 的 AppId 声明。与 G1/G2 同口径独立覆盖（反射看不见的文本形态：
    /// 条件编译、分部生成、注释外声明同样落网）。
    /// </summary>
    [WpfFact]
    public void Source_Grep_No_Unauthorized_Current_Game_Declarations()
    {
        var srcDir = ResolveAppSourceDir();
        var files = Directory.GetFiles(srcDir, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .ToList();

        // R1：Current 游戏型声明（类型 名字[;{=]），授权文件白名单外
        var currentDecl = new Regex(
            @"\b(AppId|CurrentGameContext|BoundGame|GameInfo)\??\s+\w*Current\w*\s*[;{=]",
            RegexOptions.Compiled);
        // R2：public set 的 AppId 声明
        var publicSetAppId = new Regex(
            @"(?i)\bpublic\b[^\n;{}]*\bAppId\??\s+\w+\s*\{[^\n{}]*\bset\b",
            RegexOptions.Compiled);

        var violations = new List<string>();
        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            var isAuthorizedHolderFile = name == "DefaultGameService.cs";
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (currentDecl.IsMatch(line) && !isAuthorizedHolderFile)
                    violations.Add($"{Path.GetFileName(file)}:{i + 1} Current 游戏声明: {line.Trim()}");
                if (publicSetAppId.IsMatch(line))
                    violations.Add($"{Path.GetFileName(file)}:{i + 1} public set AppId: {line.Trim()}");
            }
        }
        Assert.True(violations.Count == 0,
            "NoSecondCurrentGame 源码级违约：\n" + string.Join("\n", violations));
    }

    private static bool IsGameType(Type t)
    {
        var name = t.IsGenericType ? t.GetGenericTypeDefinition().Name : t.Name;
        var cleaned = name.Split('`')[0];
        return GameTypes.Contains(cleaned)
            || (t.IsGenericType && GameTypes.Contains(t.GetGenericTypeDefinition().Name.Split('`')[0]))
            || Nullable.GetUnderlyingType(t) is { } u && IsGameType(u);
    }

    private static bool IsAppId(Type t)
        => t == typeof(AppId) || Nullable.GetUnderlyingType(t) == typeof(AppId);

    /// <summary>
    /// 编译器生成成员判定：名字含 '&lt;'/ PREVIOUS（自动属性后备字段
    /// <c>&lt;X&gt;k__BackingField</c>、lambda 闭包类 <c>&lt;&gt;c__DisplayClass</c>
    /// 捕获的字段=方法参数传播的机器形态，非可变产品状态，两轴均排除）。
    /// </summary>
    private static bool IsCompilerGenerated(MemberInfo m)
        => m.Name.Contains('<')
        || (m.DeclaringType?.Name.Contains('<') ?? false)
        || (m.DeclaringType?.IsDefined(typeof(CompilerGeneratedAttribute), true) ?? false);
    private static bool IsInitOnly(PropertyInfo prop)
    {
        var setter = prop.GetSetMethod(nonPublic: true);
        if (setter is null) return false;
        return setter.ReturnParameter.GetRequiredCustomModifiers()
            .Any(m => m.Name == "IsExternalInit");
    }

    /// <summary>
    /// 定位 src/Swdm2.App 源码目录：BaseDirectory 逐级向上找含
    /// src/Swdm2.App 子目录的祖先（UiTests bin 与 driver bin 两布局均可及；
    /// driver bin 复制 Swdm2.App.dll 副本见 UiTestsDriver/Program.cs)。
    /// </summary>
    private static string ResolveAppSourceDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Swdm2.App");
            if (Directory.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException(
            "NoSecondCurrentGame 守卫无法定位 src/Swdm2.App（repo 结构变动？报 captain）");
    }
}
