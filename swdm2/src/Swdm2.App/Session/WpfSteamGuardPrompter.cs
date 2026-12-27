using System.Windows;
using System.Windows.Threading;
using Swdm2.App.Views;
using Swdm2.Steam.Cdn;

namespace Swdm2.App.Session;

/// <summary>
/// Steam Guard 收码器（D4.1 A11 模式，SCA SteamAuth §4 教训 #6):
/// 后台登录任务 await <see cref="PromptGuardCodeAsync"/> →
/// <see cref="Dispatcher.Invoke"/> 切 UI 线程 <see cref="SteamGuardDialog"/>.ShowDialog()
/// 模态阻塞主窗口 → <see cref="TaskCompletionSource{String}"/> 唤醒后台 await。
/// 取消（null)→登录侧 AuthRequired 不重试。
/// </summary>
public sealed class WpfSteamGuardPrompter : ISteamGuardPrompter
{
    public async Task<string?> PromptGuardCodeAsync(string account, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var application = Application.Current;
        if (application?.Dispatcher is not { } dispatcher
            || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished) return null;

        return await dispatcher.InvokeAsync(async () =>
        {
            // Login may start before MainWindow is constructed or shown. An unshown
            // owner does not establish the main window's native modal lifetime.
            var owner = await WaitForOwnerReadyAsync(dispatcher, () => application.MainWindow, ct);
            if (owner is null) return null;
            ct.ThrowIfCancellationRequested();
            if (!owner.IsLoaded || !owner.IsVisible || dispatcher.HasShutdownStarted) return null;
            var dialog = new SteamGuardDialog(account) { Owner = owner };
            var closed = false;
            dialog.Closed += (_, _) => closed = true;
            void CloseDialog()
            {
                if (!closed) dialog.Close();
            }
            void OwnerClosed(object? sender, EventArgs e) => CloseDialog();
            owner.Closed += OwnerClosed;
            using var registration = ct.Register(() =>
            {
                if (!dispatcher.HasShutdownStarted)
                    dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(CloseDialog));
            });
            try
            {
                ct.ThrowIfCancellationRequested();
                var accepted = dialog.ShowDialog(); // Keep the real WPF modal loop.
                ct.ThrowIfCancellationRequested();
                return accepted == true ? dialog.Code : null;
            }
            finally
            {
                owner.Closed -= OwnerClosed;
                CloseDialog();
            }
        }, DispatcherPriority.Normal, ct).Task.Unwrap().ConfigureAwait(false);
    }

    internal static async Task<Window?> WaitForOwnerReadyAsync(Dispatcher dispatcher,
        Func<Window?> getOwner, CancellationToken ct)
    {
        dispatcher.VerifyAccess();
        ct.ThrowIfCancellationRequested();
        if (dispatcher.HasShutdownStarted) return null;
        var ready = new TaskCompletionSource<Window?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Window? observed = null;
        void OwnerClosed(object? sender, EventArgs e) => ready.TrySetResult(null);
        void Shutdown(object? sender, EventArgs e) => ready.TrySetResult(null);
        void CheckOwner(object? sender, EventArgs e)
        {
            var owner = getOwner();
            if (!ReferenceEquals(observed, owner))
            {
                if (observed is not null) observed.Closed -= OwnerClosed;
                observed = owner;
                if (observed is not null) observed.Closed += OwnerClosed;
            }
            if (owner is { IsLoaded: true, IsVisible: true }) ready.TrySetResult(owner);
        }
        // Polling also handles MainWindow being assigned after this request begins;
        // WPF has no MainWindowChanged event. Never block its startup dispatcher.
        var timer = new DispatcherTimer(DispatcherPriority.Loaded, dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(25)
        };
        timer.Tick += CheckOwner;
        dispatcher.ShutdownStarted += Shutdown;
        using var registration = ct.Register(() => ready.TrySetCanceled(ct));
        try
        {
            CheckOwner(null, EventArgs.Empty);
            timer.Start();
            return await ready.Task;
        }
        finally
        {
            timer.Stop();
            timer.Tick -= CheckOwner;
            dispatcher.ShutdownStarted -= Shutdown;
            if (observed is not null) observed.Closed -= OwnerClosed;
        }
    }
}
