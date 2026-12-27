namespace Swdm2.Core.Domain;

/// <summary>
/// 新闻域错误码（C1：仿 <c>SteamError</c> 风格新建，不复用 SteamError，避免跨域语义耦合）。
/// 新闻两通道零账号零 key，故无 AuthRequired 语义（research 实测匿名 200）。
/// 失败传播一律走 <c>Result&lt;T, NewsError&gt;</c>。
/// </summary>
public enum NewsError
{
    /// <summary>无错误（预留给默认值/反序列化兜底；业务禁止用它表示成功，成功走 Result.Ok）。</summary>
    None,

    /// <summary>网络层不可达（DNS/TCP 失败，代理配置问题引导）。</summary>
    Network,

    /// <summary>超时（响应未在超时窗内返回）。</summary>
    Timeout,

    /// <summary>熔断器开启中（冷却后半开重试）；UI 依此区分网络不通与熔断保护中。</summary>
    CircuitOpen,

    /// <summary>429 限流。</summary>
    RateLimited,

    /// <summary>403 或区域封锁。</summary>
    Blocked,

    /// <summary>404 资源不存在（新闻被删/私有化）。</summary>
    NotFound,

    /// <summary>源返回空内容（无新闻条目，非错误语义的空结果也走此码由调用方区分）。</summary>
    Empty,

    /// <summary>响应解析失败（RSS/XML 结构变更或字段缺失）。</summary>
    Deserialization,

    /// <summary>用户取消。</summary>
    Cancelled,

    /// <summary>配置无效（NewsOptions 数值越界等启动期可校验错误）。</summary>
    InvalidConfiguration,

    /// <summary>主源与 RSS 降级源均不可用。</summary>
    BothSourcesFailed,
}
