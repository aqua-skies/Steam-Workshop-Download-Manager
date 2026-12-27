// SN-9 ITAD 伴生上下文（R-C 修订版）。
// R-C：原 5 字段外增加 EffectiveCountry/EffectiveCurrency/CurrencyFallback，
// 用于标注 overview/v2 货币自动回退（CN→US）的实际生效值与回退标记。
namespace Swdm2.Steam.Prices;

using System;
using Swdm2.Core.Domain;

/// <summary>
/// ITAD 价格条目的伴生上下文：店铺、降价幅度、商店页 URL、快照时间戳，
/// 以及 R-C 货币回退的实际生效国家/币种与回退标记。
/// 全部字段保证可空安全；ShopId/ShopName 为 ITAD 内部店铺标识。
/// </summary>
public sealed record ItadPriceContext
{
    public string RequestedCountry { get; init; } = "CN";
    public string PreferredCurrency { get; init; } = "CNY";
    /// <summary>ITAD 店铺标识（如 "steam"）。</summary>
    public string? ShopId { get; init; }

    /// <summary>商店展示名（如 "Steam"）。</summary>
    public string? ShopName { get; init; }

    /// <summary>当前降价幅度百分比（0-100），无则 null。</summary>
    public int? CutPercent { get; init; }

    /// <summary>Unmodified current.regular from ITAD; never inferred from cut.</summary>
    public Money? RegularPrice { get; init; }

    /// <summary>Raw current.flag. Official H/N/S meanings are mapped only at presentation.</summary>
    public string? DealFlag { get; init; }

    /// <summary>商店页 URL，无则 null。</summary>
    public Uri? Url { get; init; }

    /// <summary>ITAD current 条目的原始时间戳（UTC）。</summary>
    public DateTimeOffset? CurrentAsOf { get; init; }

    /// <summary>实际生效的请求国家代码（R-C：正常 "CN"，回退后 "US"）。</summary>
    public string EffectiveCountry { get; init; } = "CN";

    /// <summary>实际生效的响应币种（R-C：正常 "CNY"，回退后 "USD" 或实际值）。</summary>
    public string EffectiveCurrency { get; init; } = "CNY";

    /// <summary>是否发生了货币自动回退（CN 请求未返回 CNY 时改请求 US 重试一次）。</summary>
    public bool CurrencyFallback { get; init; }
}
