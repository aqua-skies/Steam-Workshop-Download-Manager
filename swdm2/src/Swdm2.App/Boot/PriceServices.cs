using System.Net.Http;
using System.Globalization;
using Swdm2.Core.Caching;
using Swdm2.Core.Credentials;
using Swdm2.Core.Paths;
using Swdm2.Steam.Prices;
using Swdm2.Steam.Resilience;

namespace Swdm2.App.Boot;

/// <summary>Public settings contain no secrets; credentials use the user's DPAPI store.</summary>
public sealed record PriceChannelSettings
{
    public string? BaseUrl { get; init; }
    public string? ModelId { get; init; }
    public bool UseLegacyItadKey { get; init; } = true;
    public string Country { get; init; } = "CN";
    public string Currency { get; init; } = "CNY";
}

public static class PriceServices
{
    private const string ItadAccount = "swdm.price.itad";
    private const string LlmAccount = "swdm.price.llm";
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private static readonly TokenBucketRateGate Rate = new(SystemTimeProvider.Instance);
    private static readonly AsyncCache<string, string> Uuids = new();
    private static IPriceChannelRouter? _router;

    public static async Task<IPriceChannelRouter> CreateRouterAsync(CancellationToken ct = default, bool forceRefresh = false)
    {
        await Gate.WaitAsync(ct);
        try
        {
            if (!forceRefresh && _router is not null) return _router;
            var config = ReadSettings();
            Validate(config);
            using var credentials = DpapiCredentialStore.FromPathService(PathService.Detect());
            var itad = await ReadSecret(credentials, ItadAccount, ct);
            if (string.IsNullOrWhiteSpace(itad) && config.UseLegacyItadKey)
                itad = new ItadKeyFileSource().TryGetKey();
            var llm = await ReadSecret(credentials, LlmAccount, ct);
            var keySource = new RuntimeKeySource(itad);
            var time = SystemTimeProvider.Instance;
            var breaker = new CircuitBreaker(time, threshold: 3, cooldownMs: 30_000);
            _router = new PriceChannelRouter(keySource,
                new ItadLookupClient(Http, ItadApiConstants.BaseUrl, keySource, Rate, breaker, Uuids),
                new ItadPriceClient(Http, ItadApiConstants.BaseUrl, keySource, Rate, breaker, time, config.Country, config.Currency),
                new LlmPriceChannel(Http, new LlmPriceOptions { BaseUrl = config.BaseUrl, ModelId = config.ModelId, ApiKey = llm }, time),
                new PriceCache(time), time, breaker);
            return _router;
        }
        finally { Gate.Release(); }
    }

    public static async Task<(PriceChannelSettings Settings, bool ItadConfigured, bool LlmKeyConfigured)> LoadSettingsAsync(CancellationToken ct = default)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var config = ReadSettings();
            using var credentials = DpapiCredentialStore.FromPathService(PathService.Detect());
            var itad = await ReadSecret(credentials, ItadAccount, ct);
            if (string.IsNullOrWhiteSpace(itad) && config.UseLegacyItadKey) itad = new ItadKeyFileSource().TryGetKey();
            var llm = await ReadSecret(credentials, LlmAccount, ct);
            return (config, !string.IsNullOrWhiteSpace(itad), !string.IsNullOrWhiteSpace(llm));
        }
        finally { Gate.Release(); }
    }

    public static async Task SaveSettingsAsync(PriceChannelSettings config, string? itadKey, string? llmKey,
        bool clearItad, bool clearLlm, CancellationToken ct = default)
    {
        Validate(config);
        await Gate.WaitAsync(ct);
        try
        {
            using var credentials = DpapiCredentialStore.FromPathService(PathService.Detect());
            if (clearItad) await credentials.DeleteAsync(ItadAccount, ct);
            else if (!string.IsNullOrWhiteSpace(itadKey)) await credentials.SetPasswordAsync(ItadAccount, itadKey.Trim().AsMemory(), ct);
            if (clearLlm) await credentials.DeleteAsync(LlmAccount, ct);
            else if (!string.IsNullOrWhiteSpace(llmKey)) await credentials.SetPasswordAsync(LlmAccount, llmKey.Trim().AsMemory(), ct);
            // A cleared/replaced credential must never silently re-enable a legacy key.
            var patch = config with
            {
                Country = config.Country.Trim().ToUpperInvariant(),
                Currency = config.Currency.Trim().ToUpperInvariant(),
                UseLegacyItadKey = config.UseLegacyItadKey && !clearItad && string.IsNullOrWhiteSpace(itadKey)
            };
            var result = AppHost.ConfigStore.UpdateSection("PriceChannels", patch);
            _router = null;
            if (!result.IsOk) throw new InvalidOperationException("价格配置保存失败，请重试。已填写的密钥不会写入配置文件。");
        }
        finally { Gate.Release(); }
    }

    public static void Validate(PriceChannelSettings config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var country = config.Country?.Trim().ToUpperInvariant();
        if (country is null || country.Length != 2 || country.Any(c => c is < 'A' or > 'Z'))
            throw new ArgumentException("价格区服须填写两位 ISO 地区代码，例如 CN 或 US。");
        try { _ = new RegionInfo(country); }
        catch (ArgumentException) { throw new ArgumentException("价格区服代码无效，请填写有效地区，例如 CN 或 US。"); }
        var currency = config.Currency?.Trim().ToUpperInvariant();
        if (currency is null || currency.Length != 3 || currency.Any(c => c is < 'A' or > 'Z'))
            throw new ArgumentException("偏好币种须填写三位 ISO 币种代码，例如 CNY 或 USD。");
        if (!CultureInfo.GetCultures(CultureTypes.SpecificCultures).Any(culture =>
            {
                try { return new RegionInfo(culture.Name).ISOCurrencySymbol == currency; }
                catch (ArgumentException) { return false; }
            }))
            throw new ArgumentException("偏好币种代码无效，请填写有效法定币种，例如 CNY 或 USD。");
        if (string.IsNullOrWhiteSpace(config.BaseUrl)) return;
        if (!Uri.TryCreate(config.BaseUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            throw new ArgumentException("API 基址须为 HTTPS 地址（本机服务可用 HTTP），且不能包含账号、查询参数或片段。");
        if (string.IsNullOrWhiteSpace(config.ModelId)) throw new ArgumentException("填写 API 基址时，请同时填写模型名称。");
    }

    private static PriceChannelSettings ReadSettings()
    {
        var result = AppHost.ConfigStore.ReadSection<PriceChannelSettings>("PriceChannels");
        if (!result.IsOk) throw new InvalidOperationException("价格配置读取失败，请在设置中检查配置文件。");
        return result.Value ?? new PriceChannelSettings();
    }

    private static async Task<string?> ReadSecret(ICredentialStore store, string account, CancellationToken ct)
    {
        var secret = await store.GetPasswordAsync(account, ct);
        return secret?.ToString();
    }

    private sealed class RuntimeKeySource(string? key) : IItadKeySource
    {
        public string? TryGetKey() => key;
    }
}
