using System.Linq;
using System.Text.RegularExpressions;
using Swdm2.Core.Logging;
using System.Windows;
using System.Windows.Input;
using Swdm2.App.Logging;
using Swdm2.Core.Domain;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;

namespace Swdm2.App.ViewModels;

/// <summary>
/// 下载任务行 VM（D3.5b 最小可测骨架；IDM 体感字段断言契约 t3 §3.2）：
/// - 状态文本映射 D3.1 七态（Queued→Preparing→Downloading→Paused/Cancelled/Failed/Completed）；
/// - 速度/ETA/分段数 null 语义=诚实 N/A（D3.2 ProgressSnapshot 契约）；
/// - 行级动作按钮启用态=状态机驱动（Pause:Preparing/Downloading，Resume:Paused，Retry:Failed，Cancel:非终态）；
/// - 皮肤级行样式（42px/RectBack/勾选竖条/双段生长）留 D5.7。
/// </summary>
public sealed class DownloadTaskRowViewModel : ViewModelBase
{
    private readonly Action<string> _copyText;
    private string _copyErrorStatus = string.Empty;
    private static readonly RegexRedactionPolicy Redaction = new();
    private readonly IDownloadProvider _provider;
    private readonly DownloadScheduler _scheduler;
    private DownloadState? _state;
    private string _stateText = "排队中";
    private string _speedText = "N/A";
    private string _etaText = "N/A";
    private string _segmentsText = "N/A";
    private string _sizeText = "N/A";
    private string _queueText = "—";
    private bool _notifiedComplete;
    private double? _progressFraction;

    public double? ProgressFraction => _progressFraction;
    public DownloadState? ProgressState => _state;
    public string ProgressText => _state == DownloadState.Completed ? "已完成"
        : _progressFraction is >= 1 ? "传输 100% · 等待校验与发布"
        : _progressFraction is { } value ? $"{Math.Floor(value * 100):0}%"
        : "总量未知";

    public DownloadTaskId Id { get; }
    public string FileName { get; }
    public string DestinationDirectory { get; }
    /// <summary>游戏 AppId（类别树=游戏→目录数据源）。</summary>
    public AppId AppId { get; }

    /// <summary>游戏名副标题（M-IA5 §1.1：App 域展示派生量，GameAliasTable 解析口径同
    /// RebuildCategories @DownloadsPageViewModel.cs:119-120，fallback $"AppId {id}"；
    /// 断言锚点 Downloads_TaskList_Item_GameName）。</summary>
    public string GameNameText { get; }

    /// <summary>状态文本（断言锚点 DownloadsPage_TaskList_Item_StateText）。</summary>
    public string StateText
    {
        get => _stateText;
        private set => SetProperty(ref _stateText, value);
    }

    public string SpeedText
    {
        get => _speedText;
        private set => SetProperty(ref _speedText, value);
    }

    public string EtaText
    {
        get => _etaText;
        private set => SetProperty(ref _etaText, value);
    }

    public string SegmentsText
    {
        get => _segmentsText;
        private set => SetProperty(ref _segmentsText, value);
    }

    public string SizeText
    {
        get => _sizeText;
        private set => SetProperty(ref _sizeText, value);
    }

    /// <summary>Q 列文本（IDM 排队序语义；Queued/Pending 计数器，空="—")。</summary>
    public string QueueText
    {
        get => _queueText;
        set => SetProperty(ref _queueText, value);
    }

    /// <summary>本行是否已记录完成通知（去重；完成不自动打开窗口）。</summary>
    public bool NotifiedComplete
    {
        get => _notifiedComplete;
        set => SetProperty(ref _notifiedComplete, value);
    }

    #region 行级动作（启用态=状态机驱动）

    public bool CanPause => _state is DownloadState.Preparing or DownloadState.Downloading;
    public bool CanResume => _state == DownloadState.Paused;
    public bool CanRetry => _state == DownloadState.Failed;
    public bool CanCancel => _state is DownloadState.Queued or DownloadState.Preparing
        or DownloadState.Downloading or DownloadState.Paused;
    public bool IsCompleted => _state == DownloadState.Completed;
    public Visibility CompletionVisibility => IsCompleted ? Visibility.Visible : Visibility.Collapsed;

    public bool CanCopyError => _state == DownloadState.Failed;
    public Visibility ErrorActionsVisibility => CanCopyError ? Visibility.Visible : Visibility.Collapsed;
    public string CopyErrorStatus
    {
        get => _copyErrorStatus;
        private set => SetProperty(ref _copyErrorStatus, value);
    }
    public string ErrorAdvice => AdviceFor(StateText);
    public ICommand CopyErrorCommand { get; }

    public ICommand PauseCommand { get; }
    public ICommand ResumeCommand { get; }
    public ICommand RetryCommand { get; }
    public ICommand CancelCommand { get; }

    #endregion

    public DownloadTaskRowViewModel(DownloadTask task, IDownloadProvider provider, DownloadScheduler scheduler, Action<string>? copyText = null)
    {
        ArgumentNullException.ThrowIfNull(task);
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _copyText = copyText ?? (text => Clipboard.SetText(text));
        CopyErrorCommand = new RelayCommand(CopyError, () => CanCopyError);
        Id = task.Id;
        FileName = task.Item.Title;
        DestinationDirectory = task.DestinationDirectory;
        AppId = task.AppId;
        // 游戏名副标题：与 DownloadsPageViewModel.RebuildCategories:119-120 同源同口径
        // （已知别名优先，未知 AppId 兜底；行 VM 属 App 域展示派生量，core/downloads 契约零改）
        GameNameText = GameAliasTable.KnownGames.FirstOrDefault(g => g.Id == task.AppId)?.Name
            ?? $"AppId {task.AppId.Value}";

        PauseCommand = new RelayCommand(() => FireAndForget(() => provider.PauseAsync(Id)), () => CanPause);
        // Resume 下游=scheduler.ResumeAsync（Paused→Downloading 再执行；下游已在 DownloadScheduler.cs:78）。
        ResumeCommand = new RelayCommand(OnResume, () => CanResume);
        RetryCommand = new RelayCommand(() => FireAndForget(async () => await scheduler.RetryAsync(Id)), () => CanRetry);
        CancelCommand = new RelayCommand(() => FireAndForget(() => provider.CancelAsync(Id)), () => CanCancel);
    }

    private void CopyError()
    {
        if (!CanCopyError) return;
        try
        {
            _copyText(SafeCopyText($"任务：{FileName}\n游戏：{GameNameText} (AppId {AppId.Value})\n错误：{StateText}\n建议：{ErrorAdvice}"));
            CopyErrorStatus = "错误已复制";
        }
        catch (Exception)
        {
            // Clipboard may be locked by another app; keep the original provider error intact.
            CopyErrorStatus = "复制失败，请稍后重试";
        }
    }

    private static string AdviceFor(string error)
    {
        // Only explicit error identifiers justify a specific recommendation.
        if (Regex.IsMatch(error, @"\b(UnauthorizedAccessException|AccessDenied)\b", RegexOptions.IgnoreCase))
            return "请检查目标目录的写入权限后重试。";
        if (Regex.IsMatch(error, @"\bDiskSpace\b", RegexOptions.IgnoreCase))
            return "请检查目标磁盘可用空间后重试。";
        if (Regex.IsMatch(error, @"\b(TimeoutException|HttpRequestException|SocketException)\b", RegexOptions.IgnoreCase))
            return "请检查网络连接，稍后重试。";
        if (Regex.IsMatch(error, @"\bInvalidChecksum\b", RegexOptions.IgnoreCase))
            return "校验失败，请重试下载。";
        return "无法确定具体原因；请保留错误信息并重试，持续失败时提供此信息排查。";
    }

    private static string SafeCopyText(string text)
    {
        // Reuse the existing credential policy; additionally omit complete URLs and header values.
        text = Regex.Replace(text, @"https?://[^\s<>""']+", "[链接已隐藏]", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"(?im)\b(authorization|proxy-authorization|cookie|set-cookie|x-[\w-]+)[""']?\s*[:=：][^\r\n]*", "$1: ***");
        text = Regex.Replace(text, @"(?i)\+login\s+[^\r\n]*", "+login [已隐藏参数]");
        text = Regex.Replace(text, @"(?i)\b(account(?:name)?|session(?:id)?|guard[_-]?code)\s*[:=：]\s*[^\s;,]+", "$1=***");
        return Redaction.Redact(text);
    }

    private void OnResume()
        => FireAndForget(async () => await _scheduler.ResumeAsync(Id));

    /// <summary>应用总线快照（UI 线程调用；事件字段 → 断言文本）。</summary>
    public void Apply(ProgressSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.State is not null)
        {
            var wasCompleted = IsCompleted;
            if (_state != snapshot.State) CopyErrorStatus = string.Empty;
            _state = snapshot.State;
            if (wasCompleted != IsCompleted)
            {
                RaisePropertyChanged(nameof(IsCompleted));
                RaisePropertyChanged(nameof(CompletionVisibility));
            }
            var stateLabel = MapState(snapshot.State.Value);
            StateText = stateLabel
                + (string.IsNullOrWhiteSpace(snapshot.Message) || snapshot.Message == stateLabel
                    ? string.Empty : $"：{snapshot.Message}");
        }
        else if (!string.IsNullOrWhiteSpace(snapshot.Message))
        {
            StateText = snapshot.Message;
        }

        RaisePropertyChanged(nameof(CanCopyError));
        RaisePropertyChanged(nameof(ErrorActionsVisibility));
        RaisePropertyChanged(nameof(ErrorAdvice));
        SpeedText = HumanSpeed(snapshot.SpeedBytesPerSec);
        EtaText = snapshot.BytesReceivedKnown ? HumanEta(snapshot.Eta) : "N/A";
        SegmentsText = snapshot.Segments is null ? "N/A" : string.Join("/", snapshot.Segments);
        SizeText = !snapshot.BytesReceivedKnown ? "不可确认" : snapshot.TotalBytes is null
            ? HumanBytes(snapshot.BytesReceived)
            : $"{HumanBytes(snapshot.BytesReceived)} / {HumanBytes(snapshot.TotalBytes.Value)}";
        _progressFraction = snapshot.BytesReceivedKnown && snapshot.TotalBytes is > 0
            ? Math.Clamp((double)snapshot.BytesReceived / snapshot.TotalBytes.Value, 0, 1) : null;
        RaisePropertyChanged(nameof(ProgressFraction));
        RaisePropertyChanged(nameof(ProgressState));
        RaisePropertyChanged(nameof(ProgressText));

        // 启用态刷新（CommandManager.RequerySuggested 联动按钮 IsEnabled）
        CommandManager.InvalidateRequerySuggested();
    }

    #region 状态文本映射（UI 中文呈现；皮肤级配色/图标留 D5.7）

    private static string MapState(DownloadState state) => state switch
    {
        DownloadState.Pending => "待定",
        DownloadState.Queued => "排队中",
        DownloadState.Preparing => "准备中",
        DownloadState.Downloading => "下载中",
        DownloadState.Paused => "已暂停",
        DownloadState.Cancelled => "已取消",
        DownloadState.Failed => "失败",
        DownloadState.Completed => "完成",
        _ => state.ToString(),
    };

    private static string HumanBytes(ulong bytes) => bytes switch
    {
        < 1024UL => $"{bytes} B",
        < 1024UL * 1024UL => $"{bytes / 1024.0:F1} KB",
        < 1024UL * 1024UL * 1024UL => $"{bytes / (1024.0 * 1024.0):F1} MB",
        _ => $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB",
    };

    private static string HumanSpeed(double bytesPerSec) =>
        bytesPerSec <= 0 ? "N/A" : HumanBytes((ulong)bytesPerSec) + "/s";

    private static string HumanEta(TimeSpan? eta) => eta switch
    {
        null => "N/A",
        { TotalHours: >= 1 } => $"{(int)eta.Value.TotalHours}h {eta.Value.Minutes}m",
        _ => $"{eta.Value.Minutes}m {eta.Value.Seconds}s",
    };

    #endregion

    private static async void FireAndForget(Func<Task> action)
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            SwdmLogging.Warning(ex, "DownloadRowAction");
            // State remains the provider/bus's responsibility; this boundary adds diagnostics only.
        }
    }

    private static void MarshalToUi(Action action)
    {
        if (Application.Current is null)
        {
            action();
            return;
        }
        Application.Current.Dispatcher.Invoke(action);
    }
}
