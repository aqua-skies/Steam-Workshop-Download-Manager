using System.IO;
using System.Windows;
using Swdm2.App.Configuration;
using Swdm2.App.Connectivity;
using Swdm2.App.Ui.Themes;
using Swdm2.App.Ui.Controls;
using Swdm2.App.Updates;
using Swdm2.App.ViewModels;
using Swdm2.Core.Options;
using Swdm2.Core.Paths;
using Xunit;

namespace Swdm2.UiTests.Tests.Settings;

public sealed class SettingsPersistenceAndUpdatesTests
{
    public SettingsPersistenceAndUpdatesTests()
    {
        if (Application.Current is null) new Application();
    }

    private static PathService NewPaths()
    {
        var root = Path.Combine(Path.GetTempPath(), "swdm-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return new PathService(PathMode.Portable, root);
    }

    private static SettingsPageViewModel NewVm(IPathService paths, ThemeService theme,
        IUpdateManager? manager = null) => new(paths, new FakeConnectivity(), theme,
            updateManager: manager ?? new FakeUpdates { IsVelopackInstalled = false },
            configStore: new ConfigStore(paths));

    [WpfFact]
    public async Task Saved_Theme_Is_Restored_Into_New_Service_And_ViewModel()
    {
        var paths = NewPaths();
        var store = new ConfigStore(paths);
        Assert.True(store.UpdateSection("Unrelated", new { Keep = "unchanged" }).IsOk);
        var vm = NewVm(paths, new ThemeService());
        foreach (var expected in new[] { SwdmTheme.Dark, SwdmTheme.FollowSystem, SwdmTheme.Light })
        {
            vm.Theme = expected;
            await vm.SaveAsync();
            Assert.Contains("已保存", vm.ValidationMessage);
            var restartedTheme = new ThemeService();
            var restarted = NewVm(paths, restartedTheme);
            Assert.Equal(expected, restarted.Theme);
            Assert.Equal(expected, restartedTheme.Current);
            Assert.Contains("unchanged", File.ReadAllText(paths.ConfigFile));
        }
    }

    [WpfFact]
    public void Legacy_Or_Invalid_Theme_Keeps_Service_Default()
    {
        foreach (var json in new[]
        {
            "{}", "{\"Appearance\":{\"Theme\":\"unknown\"}}",
            "{\"Appearance\":{\"Theme\":\"99\"}}",
            "{\"Appearance\":{\"Theme\":99}}", "{broken"
        })
        {
            var paths = NewPaths();
            Directory.CreateDirectory(Path.GetDirectoryName(paths.ConfigFile)!);
            File.WriteAllText(paths.ConfigFile, json);
            var theme = new ThemeService();
            var vm = NewVm(paths, theme);
            Assert.Equal(SwdmTheme.Dark, vm.Theme);
            Assert.Equal(theme.Current, vm.Theme);
            Assert.Equal(json, File.ReadAllText(paths.ConfigFile));
        }
    }

    [WpfFact]
    public async Task Reduced_Motion_Is_Previewed_Persisted_And_Restored_Without_Erasing_Theme()
    {
        var previous = MotionPreferences.UserReducedMotion;
        try
        {
            var paths = NewPaths();
            var vm = NewVm(paths, new ThemeService());
            vm.Theme = SwdmTheme.Dark;
            vm.ReducedMotion = true;
            Assert.True(MotionPreferences.ReduceMotion);
            await vm.SaveAsync();
            MotionPreferences.UserReducedMotion = false;
            var restored = NewVm(paths, new ThemeService());
            Assert.True(restored.ReducedMotion);
            Assert.True(MotionPreferences.ReduceMotion);
            Assert.Equal(SwdmTheme.Dark, restored.Theme);
            restored.ReducedMotion = false;
            await restored.SaveAsync();
            Assert.False(NewVm(paths, new ThemeService()).ReducedMotion);
        }
        finally { MotionPreferences.UserReducedMotion = previous; }
    }

    [WpfFact]
    public void Overwrite_Installation_Disables_All_Automatic_Update_Commands()
    {
        var manager = new FakeUpdates { IsVelopackInstalled = false };
        var vm = NewVm(NewPaths(), new ThemeService(), manager);
        Assert.False(vm.CheckUpdateCommand.CanExecute(null));
        Assert.False(vm.DownloadUpdateCommand.CanExecute(null));
        Assert.False(vm.ApplyUpdateCommand.CanExecute(null));
        Assert.Equal(Visibility.Visible, vm.UpdateOverwriteHintVisibility);
        Assert.Contains("自动升级不可用", vm.UpdateMessage);
        vm.CheckUpdateCommand.Execute(null);
        Assert.Equal(0, manager.CheckCalls);
    }

    [WpfFact]
    public async Task Update_Commands_And_Mirrors_Follow_Busy_Available_Ready_And_Applied()
    {
        var manager = new FakeUpdates();
        var vm = NewVm(NewPaths(), new ThemeService(), manager);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        Assert.True(vm.CheckUpdateCommand.CanExecute(null));
        var checking = vm.Updates!.CheckAsync();
        Assert.False(vm.CheckUpdateCommand.CanExecute(null));
        Assert.False(vm.DownloadUpdateCommand.CanExecute(null));
        manager.CheckResult.SetResult(new UpdateInfo(new Version(2, 2), 42, null));
        await checking;
        Assert.True(vm.DownloadUpdateCommand.CanExecute(null));
        Assert.False(vm.ApplyUpdateCommand.CanExecute(null));
        var downloading = vm.Updates.DownloadAsync();
        Assert.Equal(Visibility.Visible, vm.UpdateProgressVisibility);
        Assert.False(vm.CheckUpdateCommand.CanExecute(null));
        Assert.False(vm.DownloadUpdateCommand.CanExecute(null));
        manager.Progress!.Report(47);
        Assert.Equal(47, vm.UpdateDownloadProgress);
        manager.DownloadResult.SetResult(true);
        await downloading;
        Assert.True(vm.ApplyUpdateCommand.CanExecute(null));
        Assert.False(vm.DownloadUpdateCommand.CanExecute(null));
        vm.ApplyUpdateCommand.Execute(null);
        Assert.False(vm.ApplyUpdateCommand.CanExecute(null));
        vm.ApplyUpdateCommand.Execute(null);
        Assert.Equal(1, manager.ApplyCalls);
        manager.ApplyResult.SetResult(true);
        await System.Windows.Threading.Dispatcher.Yield();
        Assert.Equal(UpdateService.UpdateState.Applied, vm.Updates.State);
        Assert.False(vm.ApplyUpdateCommand.CanExecute(null));
        Assert.Contains(nameof(vm.UpdateDownloadProgress), changed);
        Assert.Contains(nameof(vm.UpdateMessage), changed);
        Assert.Contains(nameof(vm.UpdateProgressVisibility), changed);
    }

    private sealed class FakeUpdates : IUpdateManager
    {
        public bool IsVelopackInstalled { get; set; } = true;
        public Version? CurrentVersion => new Version(2, 1);
        public TaskCompletionSource<UpdateInfo?> CheckResult { get; } = new();
        public TaskCompletionSource<bool> DownloadResult { get; } = new();
        public TaskCompletionSource<bool> ApplyResult { get; } = new();
        public IProgress<int>? Progress;
        public int CheckCalls;
        public int ApplyCalls;
        public Task<UpdateInfo?> CheckForUpdatesAsync(CancellationToken ct = default)
        { CheckCalls++; return CheckResult.Task; }
        public Task DownloadUpdatesAsync(UpdateInfo info, IProgress<int>? progress = null,
            CancellationToken ct = default)
        { Progress = progress; return DownloadResult.Task; }
        public Task ApplyUpdatesAsync(UpdateInfo info, CancellationToken ct = default)
        { ApplyCalls++; return ApplyResult.Task; }
    }

    private sealed class FakeConnectivity : IConnectivityController
    {
        public ProxyMode CurrentProxyMode => ProxyMode.SystemProxy;
        public string? CustomProxyUrl => null;
#pragma warning disable CS0067
        public event EventHandler? ProxyModeChanged;
#pragma warning restore CS0067
        public Task RefreshAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task SwitchProxyModeAsync(ProxyMode mode, string? customProxyUrl,
            CancellationToken ct = default) => Task.CompletedTask;
    }
}
