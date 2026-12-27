// SN-9 ITAD HTTP 出站保护层：限流闸门许可 + key 头注入 + 状态码错误映射 + 超时。
// 熔断由调用方经 PriceResilience.ExecuteAsync 外层包裹（本方法只做单次请求级保护）。
// 纪律：key 只从 IItadKeySource 内存读取并以 ITAD-API-Key 头发送，永不落盘/回显。
namespace Swdm2.Steam.Prices;

using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Results;
using Swdm2.Steam.Resilience;

/// <summary>ITAD HTTP 200 响应体。</summary>
internal sealed record ItadResponse(string Body);

/// <summary>
/// ITAD HTTP 调用门面：限流许可 → 请求头（key）→ 超时链接 → 状态码映射。
/// </summary>
internal static class ItadHttp
{
    /// <summary>ITAD-API-Key 请求头名（ITAD 官方约定）。</summary>
    private const string KeyHeader = "ITAD-API-Key";

    /// <summary>
    /// 发一次受保护的 ITAD 请求。
    /// </summary>
    /// <param name="jsonBody">POST 的 JSON 请求体（GET 传 null）。</param>
    /// <param name="queryString">完整 query 串（如 "country=CN"）；null 不附加。</param>
    public static async Task<Result<ItadResponse, PriceError>> SendAsync(
        HttpClient http,
        string baseUrl,
        string path,
        bool isPost,
        string? jsonBody,
        string? queryString,
        IItadKeySource? keySource,
        IItadRateGate rateGate,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(rateGate);

        var permit = await rateGate.AcquireAsync(ct).ConfigureAwait(false);
        if (!permit.IsOk)
        {
            return Result<ItadResponse, PriceError>.Fail(permit.Error!.Value);
        }

        var uri = BuildUri(baseUrl, path, queryString);
        using var request = new HttpRequestMessage(isPost ? HttpMethod.Post : HttpMethod.Get, uri);
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, System.Text.Encoding.UTF8, "application/json");
        }

        // 密钥纪律：只在内存中取，只入请求头；缺失则匿名请求（lookup/v1 实测匿名可用）。
        var key = keySource?.TryGetKey();
        if (!string.IsNullOrEmpty(key))
        {
            request.Headers.TryAddWithoutValidation(KeyHeader, key);
        }

        HttpResponseMessage? response = null;
        try
        {
            // Only cancellation of the caller token means user cancellation; HttpClient deadlines are timeouts.
            response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return Result<ItadResponse, PriceError>.Fail(ct.IsCancellationRequested ? PriceError.Cancelled : PriceError.Timeout);
        }
        catch (HttpRequestException)
        {
            return Result<ItadResponse, PriceError>.Fail(PriceError.Network);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                // 403：key 缺失/无效。稳定配置态，不重试、不计熔断（R2）。
                return Result<ItadResponse, PriceError>.Fail(PriceError.KeyNotConfigured);
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var retryAfter = ParseRetryAfter(response);
                rateGate.NotifyRateLimited(retryAfter);
                return Result<ItadResponse, PriceError>.Fail(PriceError.RateLimited);
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Result<ItadResponse, PriceError>.Fail(PriceError.NotFound);
            }

            if ((int)response.StatusCode >= 400)
            {
                return Result<ItadResponse, PriceError>.Fail(PriceError.Network);
            }

            // Body readers may cancel independently too. Preserve the same caller/timeout distinction.
            // ResponseHeadersRead means HttpClient.Timeout itself only bounds the header phase.
            string body;
            try
            {
                body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return Result<ItadResponse, PriceError>.Fail(ct.IsCancellationRequested ? PriceError.Cancelled : PriceError.Timeout);
            }
            return Result<ItadResponse, PriceError>.Ok(new ItadResponse(body));
        }
    }

    internal static Uri BuildUri(string baseUrl, string path, string? countryQuery)
    {
        var baseUri = new Uri(baseUrl.EndsWith("/", StringComparison.Ordinal) ? baseUrl : baseUrl + "/");
        var relative = path.TrimStart('/');
        var builder = new UriBuilder(new Uri(baseUri, relative))
        {
            Query = countryQuery ?? string.Empty,
        };
        return builder.Uri;
    }

    private static int ParseRetryAfter(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("Retry-After", out var values))
        {
            foreach (var v in values)
            {
                if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var sec) && sec > 0)
                {
                    return sec;
                }

                if (DateTimeOffset.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
                {
                    var delta = (date - DateTimeOffset.UtcNow).TotalSeconds;
                    if (delta > 0)
                    {
                        return (int)Math.Min(delta, int.MaxValue);
                    }
                }
            }
        }

        // 无 Retry-After：保守暂停一个补充周期（5s×1 令牌默认），由令牌桶钳制上限。
        return 5;
    }
}
