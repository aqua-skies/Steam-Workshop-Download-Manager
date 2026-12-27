// SN-9 契约测试：PriceError 12 码（无 None）、ItadPriceContext R-C 默认值、PriceBundle 默认标记。
// Review §4 硬约束：PriceError.None 已删除——成功只走 Result.Ok。
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Prices;
using Xunit;

namespace Swdm2.Steam.Tests.Prices;

public class PriceErrorContractTests
{
    [Fact]
    public void PriceError_不含None成员()
    {
        Assert.DoesNotContain("None", Enum.GetNames(typeof(PriceError)));
    }

    [Theory]
    [InlineData(PriceError.KeyNotConfigured)]
    [InlineData(PriceError.LlmNotConfigured)]
    [InlineData(PriceError.InvalidConfiguration)]
    [InlineData(PriceError.NotFound)]
    [InlineData(PriceError.Network)]
    [InlineData(PriceError.Timeout)]
    [InlineData(PriceError.RateLimited)]
    [InlineData(PriceError.Deserialization)]
    [InlineData(PriceError.LlmRefused)]
    [InlineData(PriceError.LlmOutlierDiscarded)]
    [InlineData(PriceError.BothFailed)]
    [InlineData(PriceError.Cancelled)]
    public void PriceError_十二码全部就绪(PriceError error)
    {
        Assert.True(Enum.IsDefined(error));
    }

    [Fact]
    public void ItadPriceContext_R三字段默认值为中国主请求()
    {
        var context = new ItadPriceContext();
        Assert.Equal("CN", context.EffectiveCountry);
        Assert.Equal("CNY", context.EffectiveCurrency);
        Assert.False(context.CurrencyFallback);
    }

    [Fact]
    public void PriceBundle_LlmSupplemented默认false()
    {
        var snapshot = new PriceSnapshot(PriceSource.Itad, new DateTimeOffset(2026, 10, 2, 12, 0, 0, TimeSpan.Zero), true);
        var bundle = new PriceBundle(snapshot, ItadContext: null);
        Assert.False(bundle.LlmSupplemented);
        Assert.Same(snapshot, bundle.Snapshot);
    }
}
