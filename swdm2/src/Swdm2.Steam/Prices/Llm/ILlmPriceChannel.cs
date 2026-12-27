// SN-9 LLM 价格通道契约。
namespace Swdm2.Steam.Prices;

using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;

/// <summary>
/// LLM 兜底价格通道：向配置的在线 LLM API 发结构化 JSON 查询，
/// 返回带置信度与来源标注的报价候选。
/// </summary>
public interface ILlmPriceChannel
{
    /// <summary>
    /// 查询一个游戏的报价候选。
    /// 未配置（三空位缺一）→ Fail(LlmNotConfigured)（不触网络）；
    /// 模型拒答/空内容/finish_reason 非 stop → Fail(LlmRefused)；
    /// 有 baseline 且报价越 ±50% 界 → Fail(LlmOutlierDiscarded)（不重试）；
    /// 解析失败 → Fail(Deserialization)；429 → RateLimited。
    /// </summary>
    /// <param name="baselineCurrent">基准价（通常为 ITAD 当前价）；null 表示无基准，跳过离群判定。</param>
    Task<Result<LlmPriceCandidate, PriceError>> GetPriceAsync(
        AppId appId,
        string? title,
        Money? baselineCurrent,
        CancellationToken ct = default);
}
