using System.ComponentModel;
using System.Runtime.CompilerServices;
using Swdm2.App.Configuration;
using Swdm2.Core.Paths;
using Swdm2.Core.Results;

namespace Swdm2.App.Games;

/// <summary>
/// 默认游戏服务（D5.20c/t64):设置页「绑定游戏」实物落地。
/// - 持久化=S0.1 统一单写者 ConfigStore.UpdateSection("DefaultGame")节级 merge
///   （t57 SettingsPage 同文件 Steam/Appearance 等节原样保留=交错序列重启不互擦；
///   写失败以 Result&lt;BoundGame,ConfigError&gt; 显式返回，不再静默吞）
/// - 单例 Current + Changed 事件=主页 DefaultGameCard/Tiles 立即响应
/// - sample 仅离线兜底（无配置=空态灰字引导，不造假数据）
/// </summary>
public sealed class DefaultGameService : INotifyPropertyChanged
{
    /// <summary>配置节键（与 2.0.2 存量 config.json 结构逐字兼容）。</summary>
    internal const string SectionName = "DefaultGame";

    /// <summary>默认游戏快照（null=未绑定=空态）。 </summary>
    public BoundGame? Current { get; private set; }
    private BoundGame? _persisted;
    public ConfigError? PersistenceError { get; private set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>从 ConfigFile 加载（未配置=null 空态诚实）。 </summary>
    public void Load(IPathService paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        Current = ReadConfigured(paths);
        _persisted = Current;
        PersistenceError = null;
        OnPropertyChanged(nameof(Current));
    }

    /// <summary>
    /// 绑定并持久化（设置页选中调用）。
    /// 写失败不阻断内存绑定（Current 已设、PropertyChanged 已广播），但以
    /// <see cref="Result{T,TErr}"/> 错误态显式返回=调用方可见（S0.1 治理静默 catch）。
    /// </summary>
    public Result<BoundGame, ConfigError> Bind(IPathService paths, BoundGame game)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(game);
        if (Current == game && _persisted == game && PersistenceError is null)
            return Result<BoundGame, ConfigError>.Ok(game); // Only a successful write is idempotent.
        Current = game;
        var write = new ConfigStore(paths).UpdateSection(SectionName,
            new DefaultGameSection(game.AppId, game.Title, game.IconUrl));
        PersistenceError = write.IsOk ? null : write.Error ?? ConfigError.None;
        if (write.IsOk) _persisted = game;
        OnPropertyChanged(nameof(Current));
        OnPropertyChanged(nameof(PersistenceError));
        return write.IsOk
            ? Result<BoundGame, ConfigError>.Ok(game)
            : Result<BoundGame, ConfigError>.Fail(write.Error ?? ConfigError.None);
    }

    private static BoundGame? ReadConfigured(IPathService paths)
    {
        var result = new ConfigStore(paths).ReadSection<DefaultGameSection>(SectionName);
        if (!result.IsOk)
            return null; // 读失败=空态（诚实不崩；错误码已可区分，S1.1 CurrentGameContext 消费）
        var section = result.Value;
        return section is { AppId: > 0 } s
            ? new BoundGame(s.AppId, s.Title ?? string.Empty, s.IconUrl)
            : null; // 节缺失/无 AppId=未配置
    }

    /// <summary>DefaultGame 节 DTO（PascalCase 序列化=与存量 config.json 兼容）。</summary>
    private sealed record DefaultGameSection(int AppId, string? Title, string? IconUrl);

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>已绑定游戏（AppId+名称+图标 URL;IconUrl 可空=本地无图标）。 </summary>
public sealed record BoundGame(int AppId, string Title, string? IconUrl);