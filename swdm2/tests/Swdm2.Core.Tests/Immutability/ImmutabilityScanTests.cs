using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using Swdm2.Core.Domain;

namespace Swdm2.Core.Tests.Immutability;

/// <summary>
/// C4 反射自动化通道：扫描 Swdm2.Core 程序集中的 sealed record，自动验证不可变形状不变量。
/// **补充而非替代** Domain/ImmutabilityTests.cs 的 7 个手写行为测（防御拷贝、Equals 集合语义等仍手写——
/// 反射只查形状，不查行为）。新 record 类型（如 C1 的 NewsItem）自动获得覆盖，切断 L5 债务生成机制。
/// </summary>
public sealed class ImmutabilityScanTests
{
    /// <summary>
    /// A 实证：当前 Core 全部 sealed record（AppId/CollectionDetails/CurrentGameContext/DownloadTask/
    /// DownloadTaskId/GameInfo/ModLibraryEntry/Money/NewsId/NewsItem/PriceSnapshot/PublishedFileId/UgcId/
    /// WorkshopItem）形状合规——init-only setter + 集合只读暴露。
    /// </summary>
    [Fact]
    public void Core_Sealed_Records_Are_Init_Only_With_ReadOnly_Collections()
    {
        var violations = ImmutabilityScanner.ScanAssembly(typeof(AppId).Assembly);

        Assert.Empty(violations);
    }

    /// <summary>A 实证（破坏副本 1/2）：普通 public setter 必须被判违规。</summary>
    [Fact]
    public void Bad_Sample_Mutable_Setter_Is_Flagged()
    {
        var violations = ImmutabilityScanner.Scan(new[] { typeof(BadMutableSample) });

        Assert.Contains(violations, v =>
            v.Contains(nameof(BadMutableSample)) &&
            v.Contains(nameof(BadMutableSample.X)) &&
            v.Contains("init"));
    }

    /// <summary>A 实证（破坏副本 2/2）：暴露 List&lt;T&gt; 的集合属性必须被判违规。</summary>
    [Fact]
    public void Bad_Sample_Mutable_Collection_Is_Flagged()
    {
        var violations = ImmutabilityScanner.Scan(new[] { typeof(BadMutableSample) });

        Assert.Contains(violations, v =>
            v.Contains(nameof(BadMutableSample)) &&
            v.Contains(nameof(BadMutableSample.Y)) &&
            v.Contains("List"));
    }

    /// <summary>B 实证：同一样例改成合规形态（init-only + IReadOnlyList）后违规列表为空。</summary>
    [Fact]
    public void Compliant_Sample_Passes()
    {
        var violations = ImmutabilityScanner.Scan(new[] { typeof(CompliantSample) });

        Assert.Empty(violations);
    }
}

/// <summary>
/// 不可变形状扫描器（纯函数，可注入 Type 集合重载供 A/B 实证）。
/// 判据（core_c4_c6_design.md §1.2）：
///  类型筛选=IsClass &amp;&amp; IsSealed &amp;&amp; IsRecord；.NET 8 无 IsRecord API，用编译器为 record 合成的
///  public 实例方法 &lt;Clone&gt;$ 作判据（record struct 亦带之，但被 !IsClass 排除）。
///  sealed 非 record 类（DownloadOptions/SteamOptions/PathOptions 等合法可变 Options 对象、
///  DpapiCredentialStore/PathService/AsyncCache 等有状态服务）不在扫描范围——不可变性只约束领域值对象。
///  排除：枚举、接口、委托、嵌套私有类型（实现细节）。
///  断言一（init-only）：公共实例属性（declared，非继承）的 setter 必须 init-only
///  ——GetSetMethod(nonPublic:true) 为 null（纯 get）或其返回参数带 modreq(IsExternalInit)。
///  断言二（集合只读）：集合类型属性必须以 IReadOnlyList&lt;&gt;/IReadOnlyCollection&lt;&gt;/
///  IReadOnlyDictionary&lt;,&gt; 暴露；List&lt;T&gt;/IList&lt;T&gt;/IEnumerable&lt;T&gt;/数组等可变集合暴露=违规。
/// </summary>
internal static class ImmutabilityScanner
{
    private static readonly Type IsExternalInitType = typeof(IsExternalInit);
    private static readonly Type[] DisallowedOpenCollections =
    {
        typeof(List<>), typeof(IList<>), typeof(ICollection<>), typeof(IEnumerable<>),
        typeof(Dictionary<,>), typeof(IDictionary<,>), typeof(HashSet<>), typeof(ISet<>),
        typeof(SortedSet<>), typeof(Queue<>), typeof(Stack<>), typeof(LinkedList<>),
        typeof(SortedDictionary<,>), typeof(SortedList<,>)
    };
    private static readonly Type[] DisallowedOpenReadOnlyLookalikes =
    {
        typeof(IReadOnlyList<>), typeof(IReadOnlyCollection<>), typeof(IReadOnlyDictionary<,>)
    };

    public static IReadOnlyList<string> ScanAssembly(Assembly assembly)
        => Scan(assembly.GetTypes());

    public static IReadOnlyList<string> Scan(IEnumerable<Type> types)
    {
        var violations = new List<string>();
        foreach (var type in types)
        {
            if (type is null) continue;
            if (type.IsEnum || type.IsInterface || !type.IsClass || !type.IsSealed) continue;
            if (typeof(Delegate).IsAssignableFrom(type) || type.IsNestedPrivate) continue;
            if (!IsRecord(type)) continue;

            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (!IsInitOnly(property))
                {
                    violations.Add(
                        $"{type.FullName}: 属性 '{property.Name}' 暴露非 init-only 的公共 setter（可变状态，违反 record 不可变契约）。");
                }

                if (IsDisallowedCollection(property.PropertyType))
                {
                    violations.Add(
                        $"{type.FullName}: 属性 '{property.Name}' 暴露可变集合类型 '{property.PropertyType}'；" +
                        "集合必须以 IReadOnlyList<T>/IReadOnlyCollection<T>/IReadOnlyDictionary<TKey,TValue> 暴露。");
                }
            }
        }
        return violations;
    }

    /// <summary>record 判据：编译器为 record 合成的公共实例 &lt;Clone&gt;$ 方法（支持 with 表达式）。</summary>
    private static bool IsRecord(Type type)
        => type.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.Instance) is not null;

    /// <summary>断言一：无 setter（纯 get/计算属性）合规；有 setter 必须 init-only。</summary>
    private static bool IsInitOnly(PropertyInfo property)
    {
        var setter = property.GetSetMethod(nonPublic: true);
        if (setter is null) return true;

        var modifiers = setter.ReturnParameter.GetRequiredCustomModifiers();
        foreach (var modifier in modifiers)
        {
            if (modifier == IsExternalInitType) return true;
        }
        return false;
    }

    /// <summary>断言二：可变集合（含数组与非泛型集合接口）暴露=违规；三只读接口合规。</summary>
    private static bool IsDisallowedCollection(Type propertyType)
    {
        if (propertyType.IsArray) return true;
        if (propertyType == typeof(IEnumerable) || propertyType == typeof(IList) ||
            propertyType == typeof(ICollection) || propertyType == typeof(IDictionary))
        {
            return true;
        }
        if (!propertyType.IsGenericType) return false;

        var openGeneric = propertyType.GetGenericTypeDefinition();
        if (IsAllowedReadOnly(openGeneric)) return false;

        foreach (var disallowed in DisallowedOpenCollections)
        {
            if (openGeneric == disallowed) return true;
        }
        return false;
    }

    private static bool IsAllowedReadOnly(Type openGeneric)
    {
        foreach (var allowed in DisallowedOpenReadOnlyLookalikes)
        {
            if (openGeneric == allowed) return true;
        }
        return false;
    }
}

// A/B 破坏实证夹具（internal，仅存在于 tests 程序集，零 src 残留）：
// 同一形状两种写法——坏样本=普通 setter + List 集合；好样本=init-only + IReadOnlyList。
internal sealed record BadMutableSample
{
    public int X { get; set; }
    public List<string> Y { get; } = new();
}

internal sealed record CompliantSample
{
    public int X { get; init; }
    public IReadOnlyList<string> Y { get; init; } = Array.Empty<string>();
}
