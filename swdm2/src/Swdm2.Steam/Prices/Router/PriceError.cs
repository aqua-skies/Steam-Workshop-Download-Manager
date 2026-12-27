// SN-9 价格通道错误码。
// 设计约束（sn09_review.md §4）：删除 None 占位符——成功只通过 Result.Ok 表达，
// 业务层禁止把 None 当成功语义使用（与 core SteamError.None 占位符教训一致）。
namespace Swdm2.Steam.Prices;

/// <summary>
/// 价格通道的错误码。成功只能通过 <see cref="Result{T,TErr}.Ok"/> 表达。
/// </summary>
public enum PriceError
{
    /// <summary>ITAD API 密钥未配置（%LOCALAPPDATA%\SWDM\itad.key 缺失或为空）。</summary>
    KeyNotConfigured,

    /// <summary>LLM 三空位（BaseUrl/ModelId/ApiKey）任一未配置。</summary>
    LlmNotConfigured,

    /// <summary>配置形态非法（例如 ItadPriceOptions 字段不合法）。</summary>
    InvalidConfiguration,

    /// <summary>lookup/v1 未找到该 AppId 对应的 ITAD uuid。</summary>
    NotFound,

    /// <summary>网络层故障（连接失败、HTTP 5xx 等）。</summary>
    Network,

    /// <summary>请求超时。</summary>
    Timeout,

    /// <summary>限流保护生效：令牌桶耗尽、服务端 429 或熔断器开启。</summary>
    RateLimited,

    /// <summary>响应 JSON 解析失败或结构不符合契约。</summary>
    Deserialization,

    /// <summary>LLM 实质拒答（finish_reason 非 stop、置信度自陈 none 或空内容）。</summary>
    LlmRefused,

    /// <summary>LLM 报价触发 ±50% 离群拦截（有 baseline 时才判定）。</summary>
    LlmOutlierDiscarded,

    /// <summary>ITAD 与 LLM 双通道均失败（降级矩阵 R5）。</summary>
    BothFailed,

    /// <summary>操作被取消。</summary>
    Cancelled,
}
