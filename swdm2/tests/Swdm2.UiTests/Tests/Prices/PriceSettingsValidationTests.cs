using Swdm2.App.Boot;
using System.Text.Json;
using Xunit;

namespace Swdm2.UiTests.Tests.Prices;

public sealed class PriceSettingsValidationTests
{
    [WpfFact]
    public void Legacy_Json_Defaults_To_CN_And_CNY_And_New_Preferences_Roundtrip()
    {
        var legacy = JsonSerializer.Deserialize<PriceChannelSettings>("{\"ModelId\":\"existing\"}")!;
        Assert.Equal("CN", legacy.Country); Assert.Equal("CNY", legacy.Currency);
        var saved = legacy with { Country = "US", Currency = "USD" };
        var restored = JsonSerializer.Deserialize<PriceChannelSettings>(JsonSerializer.Serialize(saved))!;
        Assert.Equal("US", restored.Country); Assert.Equal("USD", restored.Currency);
        Assert.Equal("existing", restored.ModelId);
    }
    [WpfFact]
    public void Region_And_Currency_Are_Validated_Even_When_AI_Is_Disabled()
    {
        foreach (var country in new[] { "", "USA", "1A", "ZZ" })
            Assert.Throws<ArgumentException>(() => PriceServices.Validate(new PriceChannelSettings { Country = country }));
        foreach (var currency in new[] { "", "US", "USDD", "12$", "ZZZ", "BTC" })
            Assert.Throws<ArgumentException>(() => PriceServices.Validate(new PriceChannelSettings { Currency = currency }));
        PriceServices.Validate(new PriceChannelSettings { Country = " us ", Currency = " usd " });
        PriceServices.Validate(new PriceChannelSettings { Country = "JP", Currency = "JPY" });
    }
    [WpfFact]
    public void Empty_Settings_Keep_Optional_Channel_Disabled()
        => PriceServices.Validate(new PriceChannelSettings());

    [WpfFact]
    public void Remote_Endpoints_Require_Https_And_Do_Not_Embed_Secrets()
    {
        foreach (var url in new[] { "http://example.com/v1/", "https://user:secret@example.com/v1/", "https://example.com/v1/?key=secret", "file:///tmp" })
            Assert.Throws<ArgumentException>(() => PriceServices.Validate(new PriceChannelSettings { BaseUrl = url, ModelId = "model" }));
    }

    [WpfFact]
    public void Local_Endpoint_And_Public_Https_Endpoint_Are_Accepted()
    {
        PriceServices.Validate(new PriceChannelSettings { BaseUrl = "http://127.0.0.1:1234/v1/", ModelId = "local" });
        PriceServices.Validate(new PriceChannelSettings { BaseUrl = "https://example.com/v1/", ModelId = "cloud" });
        Assert.Throws<ArgumentException>(() => PriceServices.Validate(new PriceChannelSettings { BaseUrl = "https://example.com/v1/" }));
    }
}
