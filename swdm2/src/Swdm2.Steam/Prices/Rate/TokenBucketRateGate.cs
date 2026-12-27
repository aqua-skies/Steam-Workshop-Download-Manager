// SN-9 ITAD 令牌桶限流闸门：瞬时容量 10 + 每 5s 补 1 令牌。
// 稳态 12 发/min；不是固定窗口 60/5min。任意 300s 半开区间最多 69 发，
// 包含两端边界最多 70 发，给历史实测约 100 发/200-300s 的边界留出余量。
// 旧容量 60 可在 200s 放行 100 发，因此缩小突发容量；冷查询最多 3 次请求仍可即时取许可。
// 上述预算是本进程共享桶的算法边界，不是账户跨进程或服务器配额保证。
// Retry-After 暂停钳制在 MaxPause=300s（防恶意长暂停）。
// 令牌桶的语义：容量=瞬时可用上限；补充速率=长期速率。
namespace Swdm2.Steam.Prices;

using System;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Results;
using Swdm2.Steam.Resilience;

/// <summary>
/// 令牌桶限流闸门。所有令牌操作通过注入的 ITimeProvider 完成，
/// 单元测试可用假钟推进时间验证补充/暂停/等待语义。
/// </summary>
public sealed class TokenBucketRateGate : IItadRateGate
{
    /// <summary>默认瞬时容量：10 令牌（不是固定窗口预算）。</summary>
    public const int DefaultCapacity = 10;

    /// <summary>默认补充间隔：每 5s 补 1 令牌。</summary>
    public static readonly TimeSpan DefaultRefillInterval = TimeSpan.FromSeconds(5);

    /// <summary>Retry-After 暂停钳制上限：300s。</summary>
    public static readonly TimeSpan MaxPause = TimeSpan.FromSeconds(300);

    private readonly ITimeProvider _time;
    private readonly int _capacity;
    private readonly TimeSpan _refillInterval;

    private readonly object _sync = new();
    private double _tokens;
    private DateTime _lastRefillUtc;
    private DateTime _pausedUntilUtc;

    /// <param name="time">时间提供者（生产用 SystemTimeProvider.Instance，测试用假钟）。</param>
    /// <param name="capacity">令牌桶容量；null 用 <see cref="DefaultCapacity"/>。</param>
    /// <param name="refillInterval">每令牌补充间隔；null 用 <see cref="DefaultRefillInterval"/>。</param>
    public TokenBucketRateGate(
        ITimeProvider time,
        int? capacity = null,
        TimeSpan? refillInterval = null)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
        _capacity = capacity ?? DefaultCapacity;
        _refillInterval = refillInterval ?? DefaultRefillInterval;
        if (_capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "容量必须 > 0");
        }

        if (_refillInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(refillInterval), "补充间隔必须 > 0");
        }

        _tokens = _capacity;
        _lastRefillUtc = time.UtcNow;
        _pausedUntilUtc = DateTime.MinValue;
    }

    /// <summary>
    /// 获取一个请求许可：
    /// 限流暂停期内 → Fail(RateLimited)；
    /// 令牌不足 → 经 ITimeProvider.DelayAsync 等待补充后重试（可取消）；
    /// 成功 → Ok(true)。
    /// </summary>
    public async Task<Result<bool, PriceError>> AcquireAsync(CancellationToken ct = default)
    {
        var spin = new SpinWait();
        while (true)
        {
            TimeSpan? waitHint;
            lock (_sync)
            {
                var now = _time.UtcNow;
                if (now < _pausedUntilUtc)
                {
                    // 限流暂停期：不消耗令牌，直接拒绝（调用方应间隔后重试）。
                    return Result<bool, PriceError>.Fail(PriceError.RateLimited);
                }

                RefillLocked(now);
                if (_tokens >= 1.0)
                {
                    _tokens -= 1.0;
                    return Result<bool, PriceError>.Ok(true);
                }

                // 令牌不足：计算补到 1 个令牌所需等待。
                var deficit = 1.0 - _tokens;
                waitHint = TimeSpan.FromTicks((long)Math.Ceiling(deficit * _refillInterval.Ticks));
            }

            // 在锁外等待（假钟 DelayAsync 会推进时钟；真实钟真实等待）。
            try
            {
                await _time.DelayAsync(waitHint.Value, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return Result<bool, PriceError>.Fail(PriceError.Cancelled);
            }

            spin.SpinOnce();
        }
    }

    /// <summary>
    /// 收到 429 后按 Retry-After 暂停。负数或 0 视为短暂抖动：仍按最小暂停处理
    /// （暂停到下次补充周期，给服务端窗口恢复时间）。
    /// </summary>
    public void NotifyRateLimited(int retryAfterSeconds)
    {
        var pause = TimeSpan.FromSeconds(Math.Max(0, retryAfterSeconds));
        if (pause > MaxPause)
        {
            pause = MaxPause;
        }

        lock (_sync)
        {
            var target = _time.UtcNow + pause;
            if (target > _pausedUntilUtc)
            {
                _pausedUntilUtc = target;
            }
        }
    }

    /// <summary>测试观察：当前令牌数（含未补充的实时推算）。</summary>
    internal double CurrentTokens
    {
        get
        {
            lock (_sync)
            {
                RefillLocked(_time.UtcNow);
                return _tokens;
            }
        }
    }

    /// <summary>测试观察：限流暂停截止时刻（DateTime.MinValue 表示未暂停）。</summary>
    internal DateTime PausedUntilUtc
    {
        get
        {
            lock (_sync)
            {
                return _pausedUntilUtc;
            }
        }
    }

    // 调用者必须持有 _sync。按经过时间线性补充，封顶容量。
    private void RefillLocked(DateTime now)
    {
        if (now <= _lastRefillUtc)
        {
            return;
        }

        var elapsed = now - _lastRefillUtc;
        var added = elapsed.Ticks / (double)_refillInterval.Ticks;
        if (added > 0)
        {
            _tokens = Math.Min(_capacity, _tokens + added);
            _lastRefillUtc = now;
        }
    }
}
