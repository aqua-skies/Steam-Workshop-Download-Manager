using Swdm2.Core.Domain;

namespace Swdm2.Core.Tests.Domain;

/// <summary>
/// C5-3 债务补测：CollectionDetails（原零覆盖）。sealed record，ctor 防御性拷贝（:21 ToArray），
/// 手写 Equals/GetHashCode（:24-25 序列相等 / :27-34 逐 child 入哈希）。只补测试，零改源码；源码现状即断言依据。
/// </summary>
public sealed class CollectionDetailsTests
{
    [Fact]
    public void ChildIds_Are_Defensively_Copied_Via_Ctor()
    {
        // ctor :21 ToArray 快照——外部突变不污染领域实例（对照 ImmutabilityTests WorkshopItem_Dependencies 套路）
        var mutable = new List<PublishedFileId> { new(1), new(2) };
        var details = new CollectionDetails(new PublishedFileId(100), "集合", mutable);

        mutable.Add(new PublishedFileId(3));

        Assert.Equal(2, details.ChildIds.Count);
        Assert.Equal(new PublishedFileId(2), details.ChildIds[1]);
    }

    [Fact]
    public void Ctor_Null_And_Omitted_ChildIds_Fall_Back_To_Empty()
    {
        // ctor :21 null 合并空集——缺省/null/空集合三种入口均得非空空集合，永不 null
        var omitted = new CollectionDetails(new PublishedFileId(100), "集合");
        Assert.NotNull(omitted.ChildIds);
        Assert.Empty(omitted.ChildIds);

        var explicitNull = new CollectionDetails(new PublishedFileId(100), "集合", null);
        Assert.NotNull(explicitNull.ChildIds);
        Assert.Empty(explicitNull.ChildIds);

        var empty = new CollectionDetails(new PublishedFileId(100), "集合", Array.Empty<PublishedFileId>());
        Assert.NotNull(empty.ChildIds);
        Assert.Empty(empty.ChildIds);
    }

    [Fact]
    public void ChildIds_Are_Exposed_As_ReadOnly_List()
    {
        var details = MakeDetails();

        // 静态契约：仅以 IReadOnlyList 暴露，无写入 API
        Assert.IsAssignableFrom<IReadOnlyList<PublishedFileId>>(details.ChildIds);

        // The public view rejects writes even through IList<T>.
        Assert.Throws<InvalidCastException>(() =>
            ((List<PublishedFileId>)details.ChildIds).Add(new PublishedFileId(9)));
        Assert.Throws<NotSupportedException>(() => ((IList<PublishedFileId>)details.ChildIds)[0] = new PublishedFileId(9));
    }

    [Fact]
    public void Equality_Is_Value_Based()
    {
        // 手写 Equals :24-25（Id+Title+序列相等）/ GetHashCode :27-34（Id/Title/逐 child）
        var a = MakeDetails();
        var b = new CollectionDetails(new PublishedFileId(100), "集合", new List<PublishedFileId> { new(1), new(2) });

        Assert.Equal(a, b);                                     // 集合种类不同、序列相同 => 相等
        Assert.True(a.Equals(b));
        Assert.False(a.Equals(null));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());

        Assert.NotEqual(a, new CollectionDetails(new PublishedFileId(200), "集合", new[] { new PublishedFileId(1), new PublishedFileId(2) }));  // Id 不同
        Assert.NotEqual(a, new CollectionDetails(new PublishedFileId(100), "改名", new[] { new PublishedFileId(1), new PublishedFileId(2) }));   // Title 不同
        Assert.NotEqual(a, new CollectionDetails(new PublishedFileId(100), "集合", new[] { new PublishedFileId(1), new PublishedFileId(9) }));    // ChildIds 内容不同
        Assert.NotEqual(a, new CollectionDetails(new PublishedFileId(100), "集合", new[] { new PublishedFileId(2), new PublishedFileId(1) }));    // ChildIds 顺序不同（SequenceEqual 序列敏感）
    }

    [Fact]
    public void ChildIds_Init_Setter_Defensively_Copies_The_Source()
    {
        // C5-6: object initializers must provide the same isolation as constructors.
        var mutable = new List<PublishedFileId> { new(1) };
        var details = new CollectionDetails(new PublishedFileId(100), "集合") { ChildIds = mutable };

        mutable.Add(new PublishedFileId(2));

        Assert.Single(details.ChildIds);
        Assert.Equal(new PublishedFileId(1), details.ChildIds[0]);
    }

    private static CollectionDetails MakeDetails() =>
        new(new PublishedFileId(100), "集合", new[] { new PublishedFileId(1), new PublishedFileId(2) });
}
