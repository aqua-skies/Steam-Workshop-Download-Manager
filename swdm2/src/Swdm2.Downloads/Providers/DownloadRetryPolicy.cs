using Swdm2.Core.Options;
using Swdm2.Core.Results;

namespace Swdm2.Downloads.Providers;

/// <summary>
/// 下载 provider 自动重试策略（DL-2，四层重试轮廓第①层）：
/// <list type="bullet">
/// <item>重试集合=<see cref="SteamError.Network"/>/<see cref="SteamError.Timeout"/>/<see cref="SteamError.RateLimited"/>（Network 类错误；判定依据=重试是否可能改变结果，403/404 同构不重试）。</item>
/// <item>退避=指数 <c>min(BackoffInitialMs * 2^(attempt-2), BackoffMaxMs)</c>（attempt≥2；attempt 2 等初值，3 等初值×2 … 封顶）。</item>
/// <item>耗尽后由 Router 走既有 RouteToFallback 回退链（第②层），再耗尽才 return false → 调度器置 Failed（第④层：重试耗尽才置 Failed）。</item>
/// </list>
/// 默认值对齐 <see cref="SteamOptions"/> 的 Backoff 字段（Core 域既有 Backoff 原语；Downloads 域此前零消费=死配置，DL-2 经
/// <see cref="FromSteamOptions(SteamOptions)"/> 接通）。全部默认值「待实测重标定」——不照抄 PCL2 的 500ms 线性/10s/30s。
/// </summary>
public sealed record DownloadRetryPolicy
{
    /// <summary>最大总尝试次数（含首次；=1 表示不自动重试）。默认 3=对齐 PCL2「3 轮」结构与 DL-1 段级 3 次（待重标定）。</summary>
    public int MaxAttempts { get; init; } = 3;

    /// <summary>指数退避初值（ms）。默认 5000=对齐 <see cref="SteamOptions.BackoffInitialMs"/>（待重标定：下载链故障恢复常亚秒级，候选 1000-2000ms）。</summary>
    public int BackoffInitialMs { get; init; } = 5000;

    /// <summary>指数退避上限（ms）。默认 90000=对齐 <see cref="SteamOptions.BackoffMaxMs"/>（待重标定：候选 30000ms）。</summary>
    public int BackoffMaxMs { get; init; } = 90000;

    /// <summary>生产默认策略（3/5000/90000）：Router 未注入策略时启用=判据「自动重试」默认成立。</summary>
    public static readonly DownloadRetryPolicy Default = new();

    /// <summary>不自动重试（MaxAttempts=1）：首次失败即走既有回退链——现有测试注入以保持基线行为零变化；亦可用于配置位「禁用自动重试」。</summary>
    public static readonly DownloadRetryPolicy NoRetry = new() { MaxAttempts = 1 };

    /// <summary>零退避快重试（仅测试用：MaxAttempts 全保留、退避 0）。</summary>
    public static readonly DownloadRetryPolicy FastNoBackoff = new() { MaxAttempts = 3, BackoffInitialMs = 0, BackoffMaxMs = 0 };

    private static readonly HashSet<SteamError> AutoRetryableErrors = new() { SteamError.Network, SteamError.Timeout, SteamError.RateLimited };

    /// <summary>消费 Core Backoff API：从 <see cref="SteamOptions"/> 镜像退避初值/上限（MaxAttempts 固定 3）。</summary>
    public static DownloadRetryPolicy FromSteamOptions(SteamOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var policy = new DownloadRetryPolicy
        {
            MaxAttempts = 3,
            BackoffInitialMs = options.BackoffInitialMs,
            BackoffMaxMs = options.BackoffMaxMs,
        };
        policy.Validate();
        return policy;
    }

    /// <summary>错误是否属于自动重试集合（Network 类）。</summary>
    public bool IsRetryable(SteamError error) => AutoRetryableErrors.Contains(error);

    /// <summary>第 attempt 次（≥2）尝试前的退避时长；attempt&lt;2 → <see cref="TimeSpan.Zero"/>。指数：min(initial·2^(attempt-2), max)。</summary>
    public TimeSpan GetBackoff(int attempt)
    {
        if (attempt < 2 || MaxAttempts < 2)
            return TimeSpan.Zero;

        if (BackoffInitialMs <= 0)
            return TimeSpan.Zero;

        var exponent = Math.Min(attempt - 2, 30); // int 溢防御：2^30 以上无意义（BackoffMaxMs ≤ 600000）
        var delay = (long)BackoffInitialMs << exponent;
        var capped = Math.Min(delay, BackoffMaxMs);
        return TimeSpan.FromMilliseconds(Math.Max(capped, 0));
    }

    /// <summary>参数自校验（违例抛 <see cref="ArgumentOutOfRangeException"/>）：对齐 SteamOptions 的 Range 约束。</summary>
    public void Validate()
    {
        if (MaxAttempts is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(MaxAttempts), MaxAttempts, "MaxAttempts 必须 ∈ [1,10]");
        if (BackoffInitialMs is < 0 or > 60000)
            throw new ArgumentOutOfRangeException(nameof(BackoffInitialMs), BackoffInitialMs, "BackoffInitialMs 必须 ∈ [0,60000]");
        if (BackoffMaxMs is < 0 or > 600000)
            throw new ArgumentOutOfRangeException(nameof(BackoffMaxMs), BackoffMaxMs, "BackoffMaxMs 必须 ∈ [0,600000]");
        if (BackoffMaxMs < BackoffInitialMs)
            throw new ArgumentOutOfRangeException(nameof(BackoffMaxMs), BackoffMaxMs, "BackoffMaxMs 不得小于 BackoffInitialMs");
    }
}

/// <summary>自动重试状态快照（DL-2：<see cref="DownloadProviderRouter.RetryStatusFor"/> 查询返回值）。</summary>
/// <param name="Attempt">最近一次尝试序号（含首次；1=首次失败，2=第一次重试…）。</param>
/// <param name="Remaining">该次尝试之后剩余的重试次数（0=已耗尽）。</param>
public sealed record DownloadRetryStatus(int Attempt, int Remaining);
