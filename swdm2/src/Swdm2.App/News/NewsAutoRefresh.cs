using System.Windows.Threading;
using Swdm2.App.ViewModels;

namespace Swdm2.App.News;

/// <summary>Refresh only the mounted news section; leaving it stops polling and cancels work.</summary>
internal sealed class NewsAutoRefresh
{
    private readonly DispatcherTimer _timer;
    private NewsSectionPageViewModel? _viewModel;
    internal bool IsRunning => _timer.IsEnabled;
    internal TimeSpan Interval => _timer.Interval;

    internal NewsAutoRefresh()
    {
        // The plan's 15–30 minute range: use its least aggressive end.
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(30) };
        _timer.Tick += async (_, _) => await RefreshOnceAsync();
    }

    internal void Start(NewsSectionPageViewModel viewModel)
    {
        _viewModel = viewModel;
        _timer.Start();
    }

    internal void Stop()
    {
        _timer.Stop();
        _viewModel?.CancelInFlight();
        _viewModel = null;
    }

    internal Task RefreshOnceAsync()
        => IsRunning && _viewModel is { IsLoading: false } vm
            ? vm.LoadAsync(forceRefresh: true) : Task.CompletedTask;
}
