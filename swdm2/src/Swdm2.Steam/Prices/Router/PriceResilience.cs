// SN-9 价格通道熔断门面。
// 设计决策（sn09_design.md §8 + R-D）：core ResiliencePipeline.ExecuteAsync 绑定 SteamError，
// 无法承载 PriceError，故 Prices 子域写本轻量门面直接调用 ICircuitBreaker 的三个成员。
// bucket 复用现有 CircuitBreaker 实现（构造时以 "itad" 为 bucket 名登记）。
// 熔断开态对外表达为 PriceError.RateLimited（PriceError 无 CircuitOpen 码：
// 限流与熔断对消费者都是"暂时不可用，稍后重试"）。
namespace Swdm2.Steam.Prices;

using Swdm2.Core.Results;
using Swdm2.Steam.Resilience;

internal static class PriceResilience
{
    /// <summary>ITAD 通道的熔断 bucket 名（ITAD 与 Steam 各域 bucket 互不干扰）。</summary>
    public const string ItadBucket = "itad";

    /// <summary>
    /// 判定错误是否计入熔断失败计数。
    /// 不计入：KeyNotConfigured（配置缺，重试无意义）、NotFound（业务事实）、
    /// LlmRefused/LlmOutlierDiscarded（LLM 侧语义）、LlmNotConfigured、BothFailed、Cancelled。
    /// 计入：Network/Timeout/RateLimited/Deserialization（值得熔断保护的服务端/网络征兆）。
    /// </summary>
    public static bool CountsAsCircuitFailure(PriceError error) =>
        error is PriceError.Network
            or PriceError.Timeout
            or PriceError.RateLimited
            or PriceError.Deserialization;

    /// <summary>
    /// 在熔断保护下执行一次 ITAD 操作。熔断开启时立即返回 RateLimited，不调用 action。
    /// 成功记 RecordSuccess；失败按 <see cref="CountsAsCircuitFailure"/> 决定是否 RecordFailure。
    /// </summary>
    public static async Task<Result<T, PriceError>> ExecuteAsync<T>(
        ICircuitBreaker breaker,
        Func<CancellationToken, Task<Result<T, PriceError>>> action,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(breaker);
        ArgumentNullException.ThrowIfNull(action);

        if (breaker.IsOpen(ItadBucket))
        {
            return Result<T, PriceError>.Fail(PriceError.RateLimited);
        }

        // action 契约：所有可预期故障已映射为 Result.Fail（ItadHttp 捕获网络/取消/解析错误）；
        // 未预期异常直接传播，不做熔断记账（R-A 异常信道由 PriceCacheFactoryException 承载）。
        var result = await action(ct).ConfigureAwait(false);

        if (result.IsOk)
        {
            breaker.RecordSuccess(ItadBucket);
        }
        else if (CountsAsCircuitFailure(result.Error!.Value))
        {
            breaker.RecordFailure(ItadBucket);
        }

        return result;
    }
}
