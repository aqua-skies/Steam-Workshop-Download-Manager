// SN-9 ITAD overview/v2 结果包：core 快照 + ITAD 伴生上下文。
namespace Swdm2.Steam.Prices;

using Swdm2.Core.Domain;

/// <summary>
/// <see cref="ItadPriceClient"/> 单次 overview/v2 调用的解析结果：
/// 已按 R-C 货币回退规则确定 EffectiveCountry/EffectiveCurrency/CurrencyFallback，
/// 并把 current.timestamp 归一化为 UTC（core PriceSnapshot 要求 Offset==Zero）。
/// </summary>
/// <param name="Snapshot">core 不可变快照（来源/当前价/史低/方向/抓取时间）。</param>
/// <param name="Context">ITAD 伴生上下文（R-C 八字段）。</param>
public sealed record ItadPricePack(
    PriceSnapshot Snapshot,
    ItadPriceContext Context)
{
    /// <summary>响应条目的 ITAD uuid（用于按请求顺序对齐）；响应缺条目时由对齐逻辑填入目标 uuid。</summary>
    public string? Id { get; init; }
}
