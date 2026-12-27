// SN-9 LLM 价格通道实现（OpenAI 兼容 /chat/completions）。
// 设计 §6：prompt 三铁律 + JSON 契约；temperature=0；response_format=json_object。
// 离群拦截 ±50%（有 baseline 才判；无 baseline 跳过——设计 R6 决策"无基线不跳过离群"
// 的边界由 Router 传 baseline 实现：ITAD 失败时无 baseline，接受 LLM 单源报价。
// 拒答/低质输出不重试（R2）。
namespace Swdm2.Steam.Prices;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Resilience;

/// <summary>
/// OpenAI 兼容接口的 LLM 价格通道。构造注入裸 HttpClient + 三空位 Options。
/// </summary>
public sealed class LlmPriceChannel : ILlmPriceChannel
{
    /// <summary>离群界：报价 ∈ [0.5×baseline, 1.5×baseline] 放行（闭区间）。</summary>
    private const double OutlierLowFactor = 0.5;

    private const double OutlierHighFactor = 1.5;

    private readonly HttpClient _http;
    private readonly LlmPriceOptions _options;
    private readonly ITimeProvider _time;

    public LlmPriceChannel(HttpClient http, LlmPriceOptions options, ITimeProvider time)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <inheritdoc />
    public Task<Result<LlmPriceCandidate, PriceError>> GetPriceAsync(
        AppId appId,
        string? title,
        Money? baselineCurrent,
        CancellationToken ct = default)
    {
        if (appId is null)
        {
            throw new ArgumentNullException(nameof(appId));
        }

        if (!_options.IsConfigured)
        {
            // R2：未配置不触网络，稳定降级（不计熔断、不重试）。
            return Task.FromResult(Result<LlmPriceCandidate, PriceError>.Fail(PriceError.LlmNotConfigured));
        }

        return GetPriceInternalAsync(appId, title, baselineCurrent, ct);
    }

    private async Task<Result<LlmPriceCandidate, PriceError>> GetPriceInternalAsync(
        AppId appId,
        string? title,
        Money? baselineCurrent,
        CancellationToken ct)
    {
        var requestJson = BuildChatRequest(appId, title);
        using var request = new HttpRequestMessage(HttpMethod.Post, _options.BuildChatCompletionsUri())
        {
            Content = new StringContent(requestJson, Encoding.UTF8, "application/json"),
        };

        // 密钥纪律：只从内存 Options 取，只入 Authorization 头，永不落盘/回显。
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + _options.ApiKey);

        HttpResponseMessage? response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.Cancelled);
        }
        catch (HttpRequestException)
        {
            return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.Network);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized
                || response.StatusCode == HttpStatusCode.Forbidden)
            {
                // key 无效/模型无权限：LLM 通道本轮不可用（稳定态，不重试）。
                return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.LlmRefused);
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.RateLimited);
            }

            if ((int)response.StatusCode >= 400)
            {
                return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.Network);
            }

            string body;
            try
            {
                body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.Cancelled);
            }

            return ParseAndValidate(body, baselineCurrent);
        }
    }

    // 解析 chat 响应 → LlmPriceCandidate；含三铁律校验与离群拦截。
    internal Result<LlmPriceCandidate, PriceError> ParseAndValidate(string body, Money? baselineCurrent)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);

            var root = doc.RootElement;
        if (!root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
        {
            return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.Deserialization);
        }

        var choice = choices[0];
        var finishReason = choice.TryGetProperty("finish_reason", out var fr) && fr.ValueKind == JsonValueKind.String
            ? fr.GetString()
            : null;

        // finish_reason 非 stop（length/content_filter 等）→ 实质拒答。
        if (!string.Equals(finishReason, "stop", StringComparison.OrdinalIgnoreCase))
        {
            return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.LlmRefused);
        }

        if (!choice.TryGetProperty("message", out var messageObj)
            || !messageObj.TryGetProperty("content", out var contentEl)
            || contentEl.ValueKind != JsonValueKind.String)
        {
            return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.LlmRefused);
        }

        var content = contentEl.GetString();
        if (string.IsNullOrWhiteSpace(content))
        {
            return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.LlmRefused);
        }

        LlmPriceFact fact;
        try
        {
            fact = LlmPriceFact.Parse(content);
        }
        catch (JsonException)
        {
            return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.Deserialization);
        }

        // 置信度自陈 none/缺失 → 实质拒答。
        if (fact.Confidence == LlmConfidence.None)
        {
            return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.LlmRefused);
        }

        // 两字段全空 = 没有任何可用报价 → 拒答。
        if (fact.Current is null && fact.HistoricalLow is null)
        {
            return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.LlmRefused);
        }

        // 离群拦截：同币种才做数值比较（不同币种无可靠换算源，不判）。
        if (baselineCurrent is not null && fact.Current is not null
            && string.Equals(fact.Current.Currency, baselineCurrent.Currency, StringComparison.OrdinalIgnoreCase))
        {
            var baselineAmount = baselineCurrent.Amount;
            var amount = fact.Current.Amount;
            if (amount < (decimal)OutlierLowFactor * baselineAmount
                || amount > (decimal)OutlierHighFactor * baselineAmount)
            {
                return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.LlmOutlierDiscarded);
            }
        }

        var fetchedAt = new DateTimeOffset(_time.UtcNow, TimeSpan.Zero);
        var snapshot = new PriceSnapshot(PriceSource.LLM, fetchedAt, isAuthoritative: false)
        {
            Current = fact.Current,
            HistoricalLow = fact.HistoricalLow,
            ModelName = _options.ModelId,
        };

            return Result<LlmPriceCandidate, PriceError>.Ok(
                new LlmPriceCandidate(snapshot, fact.Confidence, fact.Sources, fact.KnowledgeCutoff));
        }
        catch (JsonException)
        {
            return Result<LlmPriceCandidate, PriceError>.Fail(PriceError.Deserialization);
        }
    }

    private string BuildChatRequest(AppId appId, string? title)
    {
        var system = LlmPromptBuilder.BuildSystemPrompt();
        var user = LlmPromptBuilder.BuildUserPrompt(appId, title, _time.UtcNow);

        var req = new
        {
            model = _options.ModelId,
            messages = new[]
            {
                new { role = "system", content = system },
                new { role = "user", content = user },
            },
            temperature = 0.0,
            response_format = new { type = "json_object" },
        };

        return JsonSerializer.Serialize(req);
    }

    // 测试观察用：离群界（只读）。
    internal static (double Low, double High) OutlierFactors => (OutlierLowFactor, OutlierHighFactor);
}

/// <summary>
/// LLM 输出 JSON 契约（prompt 明确要求的形式）：
/// { "current": {"amount":数字,"currency":"CNY"} | "unknown",
///   "historical_low": 同上 | "unknown",
///   "confidence": "high"|"medium"|"low"|"none",
///   "sources": ["..."], "knowledge_cutoff": "YYYY-MM" }
/// </summary>
internal sealed record LlmPriceFact(
    Money? Current,
    Money? HistoricalLow,
    LlmConfidence Confidence,
    IReadOnlyList<string> Sources,
    string? KnowledgeCutoff)
{
    public static LlmPriceFact Parse(string content)
    {
        using var doc = JsonDocument.Parse(content);
        var root = doc.RootElement;

        return new LlmPriceFact(
            Current: ParseMoney(root, "current"),
            HistoricalLow: ParseMoney(root, "historical_low"),
            Confidence: ParseConfidence(root),
            Sources: ParseSources(root),
            KnowledgeCutoff: root.TryGetProperty("knowledge_cutoff", out var kc)
                && kc.ValueKind == JsonValueKind.String
                    ? kc.GetString()
                    : null);
    }

    private static Money? ParseMoney(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var el))
        {
            return null;
        }

        // "unknown" 字符串 = 模型声明不知道 → null。
        if (el.ValueKind == JsonValueKind.String
            && string.Equals(el.GetString(), "unknown", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (el.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var currency = el.TryGetProperty("currency", out var c) && c.ValueKind == JsonValueKind.String
            ? c.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(currency))
        {
            return null;
        }

        decimal amount;
        if (el.TryGetProperty("amount", out var aEl) && aEl.ValueKind == JsonValueKind.Number
            && aEl.TryGetDecimal(out var decNum))
        {
            amount = decNum;
        }
        else if (el.TryGetProperty("amount", out var aStr) && aStr.ValueKind == JsonValueKind.String
            && decimal.TryParse(aStr.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var decStr))
        {
            amount = decStr;
        }
        else
        {
            return null;
        }

        try
        {
            return new Money(amount, currency!.Trim());
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static LlmConfidence ParseConfidence(JsonElement root)
    {
        if (!root.TryGetProperty("confidence", out var el) || el.ValueKind != JsonValueKind.String)
        {
            return LlmConfidence.None;
        }

        return el.GetString()!.Trim().ToLowerInvariant() switch
        {
            "high" => LlmConfidence.High,
            "medium" => LlmConfidence.Medium,
            "low" => LlmConfidence.Low,
            _ => LlmConfidence.None,
        };
    }

    private static IReadOnlyList<string> ParseSources(JsonElement root)
    {
        if (!root.TryGetProperty("sources", out var el) || el.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<string>();
        }

        var list = new List<string>();
        foreach (var item in el.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var s = item.GetString();
                if (!string.IsNullOrWhiteSpace(s))
                {
                    list.Add(s);
                }
            }
        }

        return list;
    }
}
