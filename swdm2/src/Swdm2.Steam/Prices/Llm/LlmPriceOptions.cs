// SN-9 LLM 价格通道三空位配置（零预置）。
// 密钥纪律（红线）：ApiKey 只允许运行时由装配层从 ICredentialStore（DPAPI）
// 读出填入本对象内存属性；config.json 永久禁止携带 ApiKey。
// BaseUrl/ModelId/ApiKey 三槽默认全 null = 未配置 → LlmNotConfigured。
namespace Swdm2.Steam.Prices;

using System;

/// <summary>
/// LLM 价格通道的运行时配置（三空位）。所有槽默认 null（零预置）。
/// </summary>
public sealed class LlmPriceOptions
{
    /// <summary>LLM 服务基址（如 https://api.example.com/）。默认 null。</summary>
    public string? BaseUrl { get; set; }

    /// <summary>模型标识（如 "gpt-4o-mini"）。默认 null。</summary>
    public string? ModelId { get; set; }

    /// <summary>
    /// API key：只允许装配层从 ICredentialStore（DPAPI）内存读出填入；
    /// 永不写入 config.json / 日志 / 持久存储。
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>三槽齐全且非空白才视为已配置。</summary>
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(BaseUrl)
        && !string.IsNullOrWhiteSpace(ModelId)
        && !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>规范化端点 URL：BaseUrl 补齐尾斜杠 + "chat/completions"。</summary>
    public Uri BuildChatCompletionsUri() =>
        new(
            (BaseUrl!.EndsWith("/", StringComparison.Ordinal) ? BaseUrl : BaseUrl + "/")
            + "chat/completions",
            UriKind.Absolute);
}
