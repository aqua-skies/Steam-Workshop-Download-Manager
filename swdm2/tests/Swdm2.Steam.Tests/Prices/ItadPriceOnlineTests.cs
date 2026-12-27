using Swdm2.Core.Caching;
using Swdm2.Core.Credentials;
using Swdm2.Core.Paths;
using Swdm2.Core.Domain;
using Swdm2.Steam.Prices;
using Swdm2.Steam.Resilience;
using Xunit;

namespace Swdm2.Steam.Tests.Prices;

public sealed class ItadPriceOnlineTests
{
    [Fact]
    public async Task Configured_Itad_Key_Resolves_Real_Game_And_Loads_Selected_Region_Quotes()
    {
        if (Environment.GetEnvironmentVariable("SWDM2_SKIP_ONLINE") == "1")
        {
            Console.WriteLine("[ONLINE-SKIP] ITAD network validation was explicitly disabled.");
            return;
        }
        var keys = await ReadConfiguredKeyAsync();
        if (keys is null) return;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        var time = SystemTimeProvider.Instance;
        var gate = new TokenBucketRateGate(time);
        // The lookup is public; the existing key is only sent to the official quote endpoint.
        var lookup = new ItadLookupClient(http, ItadApiConstants.BaseUrl, null, gate, null, new AsyncCache<string, string>());
        var resolved = await lookup.ResolveUuidAsync(new AppId(4000), deadline.Token);
        Assert.True(resolved.IsOk, $"Real ITAD lookup failed: {resolved.Error}");
        Assert.True(Guid.TryParse(resolved.Value, out _), "The official game mapping must return a UUID.");
        foreach (var (country, currency) in new[] { ("CN", "CNY"), ("US", "USD") })
        {
            var client = new ItadPriceClient(http, ItadApiConstants.BaseUrl, keys, gate, null, time, country, currency);
            var quote = await client.GetOverviewAsync(new[] { resolved.Value! }, deadline.Token);
            Assert.True(quote.IsOk, $"Real ITAD quote failed for {country}: {quote.Error}");
            var pack = Assert.Single(quote.Value!);
            Assert.Equal(PriceSource.Itad, pack.Snapshot.Source);
            Assert.True(pack.Snapshot.IsAuthoritative);
            Assert.NotNull(pack.Snapshot.Current);
            Assert.Equal(country, pack.Context.RequestedCountry);
            Assert.Equal(currency, pack.Context.PreferredCurrency);
            Console.WriteLine($"[ITAD-QUOTE] app=4000; requested={country}; actualRegion={pack.Context.EffectiveCountry}; current={pack.Snapshot.Current}; low={pack.Snapshot.HistoricalLow}; asOf={pack.Context.CurrentAsOf:O}; source=ITAD");
        }
    }

    // The environment override is a directory only, never a credential value.
    // Explicit overrides are authoritative: a missing credential must not silently
    // fall back to a different user's legacy file or installed credential store.
    private static async Task<IItadKeySource?> ReadConfiguredKeyAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.WriteLine("ENV-DOWNGRADE: ITAD configured-credential validation requires Windows DPAPI; network validation was not performed.");
            return null;
        }
        var overrideRoot = Environment.GetEnvironmentVariable("SWDM2_PRICE_CREDENTIAL_ROOT");
        var hasOverride = overrideRoot is not null;
        string credentialsFile;
        try
        {
            if (hasOverride)
            {
                Assert.True(!string.IsNullOrWhiteSpace(overrideRoot) && Path.IsPathFullyQualified(overrideRoot),
                    "SWDM2_PRICE_CREDENTIAL_ROOT must specify an absolute credential directory.");
                var root = Path.GetFullPath(overrideRoot!);
                Assert.True(Directory.Exists(root), "The explicit ITAD credential directory does not exist.");
                credentialsFile = Path.Combine(root, "credentials.bin");
            }
            else credentialsFile = new PathService(PathMode.Installed).CredentialsFile;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            // Do not include the supplied environment text or an inner exception.
            throw new Xunit.Sdk.XunitException("The ITAD credential directory is invalid or inaccessible.");
        }

        string? key;
        try
        {
            using var credentials = new DpapiCredentialStore(credentialsFile);
            var secret = await credentials.GetPasswordAsync("swdm.price.itad");
            key = secret?.ToString();
        }
        catch (Exception ex) when (ex is CredentialStoreException or IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            throw new Xunit.Sdk.XunitException("The selected ITAD credential store could not be read or decrypted for this Windows user.");
        }
        if (string.IsNullOrWhiteSpace(key) && !hasOverride)
            key = new ItadKeyFileSource().TryGetKey();
        if (string.IsNullOrWhiteSpace(key))
        {
            Console.WriteLine(hasOverride
                ? "ENV-DOWNGRADE: The explicitly selected credential store has no ITAD key; no legacy fallback or network validation was performed."
                : "ENV-DOWNGRADE: ITAD real quote requires a configured DPAPI or legacy key; network validation was not performed.");
            return null;
        }
        return new MemoryKeySource(key);
    }

    private sealed class MemoryKeySource(string key) : IItadKeySource
    {
        public string? TryGetKey() => key;
    }

}
