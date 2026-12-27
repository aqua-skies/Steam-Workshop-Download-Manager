// SN-9 价格快照包：core PriceSnapshot + ITAD 伴生上下文 + LLM 叠加标记。
namespace Swdm2.Steam.Prices;

using Swdm2.Core.Domain;

/// <summary>
/// Router 返回给消费者的价格快照包。
/// </summary>
/// <param name="Snapshot">core 不可变快照（来源/当前价/史低/方向/抓取时间）。</param>
/// <param name="ItadContext">ITAD 伴生上下文；LLM 兜底快照时为 null。</param>
/// <param name="LlmSupplemented">存在独立 LLM 补充报价；不会写入主快照的金额字段。</param>
public sealed record PriceBundle(
    PriceSnapshot Snapshot,
    ItadPriceContext? ItadContext,
    bool LlmSupplemented = false)
{
    /// <summary>
    /// 与 ITAD 主快照分开呈现的 AI 参考报价。只携带主渠道缺失的金额字段，
    /// Source 恒为 LLM、IsAuthoritative 恒为 false；不得使用 ITAD 徽章或史低断言。
    /// </summary>
    public LlmPriceCandidate? LlmSupplement { get; init; }
}
