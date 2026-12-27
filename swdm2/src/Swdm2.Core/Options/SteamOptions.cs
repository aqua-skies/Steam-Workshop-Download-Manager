using System.ComponentModel.DataAnnotations;

namespace Swdm2.Core.Options;

/// <summary>
/// Steam 域可调参数。C7：**所有数值为 1.x/开源项目起点，交付前必须由重标定任务实测锁定**
/// （经验复验纪律：先问"能否缩短/能否更小/能否更大"再验证采纳）。
/// 重标定任务见 architecture_2.0.md §6：D2.6=B1 退避曲线 + B2 端点节流最小间隔。
/// </summary>
public sealed class SteamOptions
{
    /// <summary>Optional existing steamcmd.exe; empty uses automatic deployment.</summary>
    public string? SteamCmdPath { get; set; }
    /// <summary>Steam login name only; no password is stored here.</summary>
    public string? AccountName { get; set; }
    /// <summary>⚠️[参数待重标定] 代理模式。默认 SystemProxy（1.x 行为：走系统代理配置）。</summary>
    public ProxyMode Proxy { get; set; } = ProxyMode.SystemProxy;

    /// <summary>自定义代理 URL（Proxy=Custom 时生效，如 http://127.0.0.1:7897）。</summary>
    [Url]
    public string? CustomProxyUrl { get; set; }

    /// <summary>
    /// ⚠️[参数待重标定] 端点差异化节流（毫秒）：[0]=社区详情页、[1]=workshop/browse。
    /// **D2.6 实测锁定**：appsettings.json=[1000,1000]——0.5s×20 连发零失败（间隔非瓶颈），
    /// 天花板≈会话累计 117 请求（非间隔维度）由 D2.4 熔断器兜底（详见 docs/calibration_1.md B2)。
    /// 注意：类默认为**空数组**——起点值只由 appsettings.json 承载（ConfigurationBinder 对预填数组是**追加**而非替换，
    /// 预填默认值会让 JSON 值静默拼接到旧值后面；空默认让绑定无歧义）。消费方须校验非空再取下标。
    /// </summary>
    [Range(0, 120000)]
    public double[] ThrottleMs { get; set; } = Array.Empty<double>();

    /// <summary>⚠️[参数待重标定] 元数据并发上限。1.x 无显式上限概念，2.0 起点 2（B3 重标定）。</summary>
    [Range(1, 16)]
    public int MaxConcurrentMetadataQueries { get; set; } = 2;

    /// <summary>⚠️[参数待重标定] 429 退避初始毫秒。B1 候选档下界 5000ms（1.x 经验值）。</summary>
    [Range(100, 60000)]
    public int BackoffInitialMs { get; set; } = 5000;

    /// <summary>⚠️[参数待重标定] 429 退避上限毫秒。B1 候选档上界 90000ms（1.x 经验值）。</summary>
    [Range(1000, 600000)]
    public int BackoffMaxMs { get; set; } = 90000;

    /// <summary>⚠️[参数待重标定] 熔断器连续失败阈值。起点 5（1.x 经验值）。</summary>
    [Range(1, 50)]
    public int CircuitThreshold { get; set; } = 5;

    /// <summary>⚠️[参数待重标定] 熔断冷却毫秒（半开重试前）。起点 60000（1.x 经验值）。</summary>
    [Range(1000, 600000)]
    public int CircuitCooldownMs { get; set; } = 60000;

    /// <summary>
    /// ⚠️[参数待重标定] Steam 元数据客户端每服务器最大连接数（D2.1 HttpClient 工厂注入 SocketsHttpHandler）。
    /// 元数据请求经节流器串行化（D2.4），无高并发需求——起点 2 而非开源下载器常见的 8-16（先问"能否更小"）。
    /// 与 DownloadOptions.MaxConnectionsPerServer（下载分片并发，D4.8 标定）不同语义。
    /// D2.6/B2 标定任务覆盖。
    /// </summary>
    [Range(1, 64)]
    public int MaxConnectionsPerServer { get; set; } = 2;
}
