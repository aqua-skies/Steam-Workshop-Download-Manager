namespace Swdm2.Core.Domain;

/// <summary>
/// "当前游戏"会话原语（C3）。不可变快照：Core 只定义契约，不持有可变状态、不提供广播；
/// 切换=生成新实例（旧实例自然失效），广播/VM 重建/失效通知放 sysfeat 域（IA 重构跨域契约经 captain 转发）。
/// 属性全部 get-only（无 init）：<c>with</c> 表达式无法改写任何字段，编译期强制"切换=新建"。
/// </summary>
public sealed record CurrentGameContext
{
    /// <summary>当前游戏（强类型 AppId：构造只接受 AppId，不接受裸 int；与工坊/下载域 AppId 同一类型隔离体系）。</summary>
    public AppId AppId { get; }

    /// <summary>快照时刻（强制 Utc：ctor 校验 Offset 为零）。</summary>
    public DateTimeOffset SnapshotAtUtc { get; }

    /// <summary>上次游戏时间（可空：未持久化/从未游玩时 null；Utc 校验同上）。</summary>
    public DateTimeOffset? LastPlayedUtc { get; }

    /// <summary>主构造（LastPlayed 可选）。非 Utc 时间戳抛 ArgumentException。</summary>
    public CurrentGameContext(AppId appId, DateTimeOffset snapshotAtUtc, DateTimeOffset? lastPlayedUtc = null)
    {
        AppId = appId;
        if (snapshotAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("CurrentGameContext 快照时刻必须为 UTC（Offset 为零）。", nameof(snapshotAtUtc));
        if (lastPlayedUtc is { } played && played.Offset != TimeSpan.Zero)
            throw new ArgumentException("CurrentGameContext 上次游戏时间必须为 UTC（Offset 为零）。", nameof(lastPlayedUtc));
        SnapshotAtUtc = snapshotAtUtc;
        LastPlayedUtc = lastPlayedUtc;
    }
}
