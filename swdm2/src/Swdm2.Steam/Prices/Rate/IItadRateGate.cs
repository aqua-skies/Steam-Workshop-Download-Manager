// SN-9 ITAD 限流闸门抽象（令牌桶）。
// 实测依据（steamnet_v2_report_01.md）：ITAD 限流天花板 ≈100 请求/窗口，
// 首个 429 在第 100 发（串行 ~1rps，Retry-After≈199s）。
// 产品默认瞬时容量 10、每 5s 补 1；任意 300s 含边界最多 70 次，不是固定窗口 60/5min。
using Swdm2.Core.Results;

namespace Swdm2.Steam.Prices;

/// <summary>
/// ITAD 出站请求的限流闸门：每次 HTTP 请求前获取许可，
/// 收到 429 时通知Retry-After 暂停。
/// </summary>
public interface IItadRateGate
{
    /// <summary>
    /// 获取一个请求许可。令牌可用（或经等待补充后可用）返回 Ok(true)；
    /// 限流暂停期内或令牌桶空且不可等待（取消）时返回 Fail。
    /// </summary>
    Task<Result<bool, PriceError>> AcquireAsync(CancellationToken ct = default);

    /// <summary>
    /// 收到服务端 429 后通知限流闸门：按 Retry-After 秒数暂停发放许可。
    /// 实现应把暂停时长钳制在安全上限内（防止恶意 Retry-After 长暂停）。
    /// </summary>
    void NotifyRateLimited(int retryAfterSeconds);
}
