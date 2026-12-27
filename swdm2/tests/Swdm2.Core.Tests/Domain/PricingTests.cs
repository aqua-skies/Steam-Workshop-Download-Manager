using Swdm2.Core.Domain;

namespace Swdm2.Core.Tests.Domain;

/// <summary>
/// C2 价格域原语单测：Money（decimal+ISO 4217）、PriceSnapshot（单一实例=单一来源快照、
/// Utc 强制、ModelName 仅 LLM）、PriceSource/PriceChange 枚举契约（Enum.IsDefined 全量遍历）。
/// </summary>
public sealed class PricingTests
{
    private static readonly DateTimeOffset FetchedAt = new(2026, 10, 9, 2, 0, 0, TimeSpan.Zero);

    // ---- Money ----

    [Fact]
    public void Money_Is_Immutable_Record()
    {
        var money = new Money(9.99m, "USD");
        var clone = money with { Amount = 19.98m };

        Assert.Equal(9.99m, money.Amount);
        Assert.Equal(19.98m, clone.Amount);
        Assert.Equal("USD", money.Currency);
        Assert.NotSame(money, clone);
    }

    [Fact]
    public void Money_Ctor_Rejects_Negative_Amount()
    {
        Assert.Throws<ArgumentException>(() => new Money(-0.01m, "USD"));
        Assert.Throws<ArgumentException>(() => new Money(-1m, "USD"));
        Assert.Throws<ArgumentException>(() => new Money(-999999.99m, "EUR"));
    }

    [Fact]
    public void Money_Ctor_Accepts_Non_Negative_Amount()
    {
        Assert.Equal(0m, new Money(0m, "USD").Amount);
        Assert.Equal(0.01m, new Money(0.01m, "USD").Amount);
        Assert.Equal(9.99m, new Money(9.99m, "USD").Amount);
    }

    [Fact]
    public void Money_Ctor_Rejects_Invalid_Currency()
    {
        Assert.Throws<ArgumentException>(() => new Money(1m, ""));
        Assert.Throws<ArgumentException>(() => new Money(1m, "   "));
        Assert.Throws<ArgumentException>(() => new Money(1m, "US"));
        Assert.Throws<ArgumentException>(() => new Money(1m, "USDD"));
        Assert.Throws<ArgumentException>(() => new Money(1m, null!));
    }

    [Fact]
    public void Money_Equality_Is_By_Currency_And_Amount()
    {
        Assert.Equal(new Money(9.99m, "USD"), new Money(9.99m, "USD"));
        Assert.True(new Money(9.99m, "USD").Equals(new Money(9.99m, "USD")));
        Assert.NotEqual(new Money(9.99m, "USD"), new Money(9.99m, "EUR"));  // 同额不同币种
        Assert.NotEqual(new Money(9.99m, "USD"), new Money(8.99m, "USD"));  // 同币种不同额
        Assert.Equal(new Money(9.99m, "USD").GetHashCode(), new Money(9.99m, "USD").GetHashCode());
    }

    [Fact]
    public void Money_ToString_Is_InvariantCulture()
    {
        Assert.Equal("9.99 USD", new Money(9.99m, "USD").ToString());
    }

    [Fact]
    public void Money_Uses_Decimal_Not_Floating_Point()
    {
        // 财务精度守护：9.99 + 0.01 == 10，decimal 逐位精确（double/float 会漂移，禁用）
        var price = new Money(9.99m, "USD");
        var bumped = price with { Amount = price.Amount + 0.01m };
        Assert.Equal(10m, bumped.Amount);
    }

    // ---- PriceSnapshot ----

    [Fact]
    public void PriceSnapshot_Is_Immutable_Record()
    {
        var snap = MakeSnapshot(PriceSource.Itad);
        var clone = snap with { Change = PriceChange.Decreased };

        Assert.Equal(PriceChange.None, snap.Change);
        Assert.Equal(PriceChange.Decreased, clone.Change);
        Assert.Equal(snap.Current, clone.Current);
        Assert.NotSame(snap, clone);
    }

    [Fact]
    public void PriceSnapshot_Default_Optional_Fields_Are_Null_Or_None()
    {
        var snap = new PriceSnapshot(PriceSource.Itad, FetchedAt, true);

        Assert.Null(snap.Current);
        Assert.Null(snap.HistoricalLow);
        Assert.Null(snap.ModelName);
        Assert.Equal(PriceChange.None, snap.Change);
    }

    [Fact]
    public void PriceSnapshot_Requires_Utc_Timestamp()
    {
        // 吸取 DownloadTask.cs:38 教训：时间戳 Kind/Offset 强制 Utc
        var local = new DateTimeOffset(2026, 10, 9, 10, 0, 0, TimeSpan.FromHours(8));

        Assert.Throws<ArgumentException>(() => new PriceSnapshot(PriceSource.Itad, local, true));
        Assert.Throws<ArgumentException>(() => MakeSnapshot(PriceSource.Itad) with { FetchedAt = local });

        var snap = new PriceSnapshot(PriceSource.Itad, FetchedAt, true);
        Assert.Equal(FetchedAt, snap.FetchedAt);
        Assert.Equal(TimeSpan.Zero, snap.FetchedAt.Offset);
    }

    [Fact]
    public void PriceSnapshot_ModelName_Only_Allowed_For_Llm_Source()
    {
        // ToS ③ 类型层禁止同字段异来源覆盖：ITAD/Unknown 快照携带模型名 → 拒绝
        Assert.Throws<ArgumentException>(() => new PriceSnapshot(PriceSource.Itad, FetchedAt, true) { ModelName = "gpt-4o" });
        Assert.Throws<ArgumentException>(() => new PriceSnapshot(PriceSource.Unknown, FetchedAt, false) { ModelName = "gpt-4o" });

        // LLM 来源携带模型名（"LLM:<model>" 强类型表达的 model 部分）
        var llm = new PriceSnapshot(PriceSource.LLM, FetchedAt, false) { ModelName = "llama3" };
        Assert.Equal("llama3", llm.ModelName);
        Assert.False(llm.IsAuthoritative);                 // LLM 呈现为"不确定"
        Assert.Equal(PriceSource.LLM, llm.Source);

        var itad = new PriceSnapshot(PriceSource.Itad, FetchedAt, true) { ModelName = null };
        Assert.Null(itad.ModelName);
    }

    [Fact]
    public void PriceSnapshot_IsAuthoritative_Marks_Source_Trust()
    {
        // 来源诚实标注契约：ITAD=权威，LLM=不确定（幻觉不得呈现为确定事实）
        var itad = MakeSnapshot(PriceSource.Itad);
        Assert.True(itad.IsAuthoritative);

        var llm = MakeSnapshot(PriceSource.LLM) with { IsAuthoritative = false };
        Assert.False(llm.IsAuthoritative);
    }

    [Fact]
    public void PriceSnapshot_Equality_Is_Value_Based()
    {
        var a = MakeSnapshot(PriceSource.Itad);
        var b = new PriceSnapshot(PriceSource.Itad, a.FetchedAt, true)
        {
            Current = new Money(9.99m, "USD"),
            HistoricalLow = new Money(4.99m, "USD"),
            Change = PriceChange.None,
        };
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());

        var c = b with { Source = PriceSource.LLM, IsAuthoritative = false, ModelName = "llama3" };
        Assert.NotEqual(a, c);
    }

    // ---- 枚举契约 ----

    [Fact]
    public void PriceSource_Members_Have_Enum_Contract()
    {
        Assert.True(Enum.IsDefined(PriceSource.Itad));
        Assert.True(Enum.IsDefined(PriceSource.LLM));
        Assert.True(Enum.IsDefined(PriceSource.Unknown));
        Array.ForEach((PriceSource[])Enum.GetValues(typeof(PriceSource)),
            e => Assert.True(Enum.IsDefined(e)));
    }

    [Fact]
    public void PriceChange_Members_Have_Enum_Contract()
    {
        Array.ForEach((PriceChange[])Enum.GetValues(typeof(PriceChange)),
            e => Assert.True(Enum.IsDefined(e)));
    }

    private static PriceSnapshot MakeSnapshot(PriceSource source) =>
        new(source, FetchedAt, source == PriceSource.Itad)
        {
            Current = new Money(9.99m, "USD"),
            HistoricalLow = new Money(4.99m, "USD"),
        };
}
