using System.IO;
using System.Text.Json;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Xml.Linq;
using Swdm2.App.Configuration;
using Swdm2.App.Connectivity;
using Swdm2.App.Ui.Controls;
using Swdm2.App.Ui.Themes;
using Swdm2.App.Updates;
using Swdm2.App.ViewModels;
using Swdm2.Core.Options;
using Swdm2.Core.Paths;

namespace Swdm2.UiTests.Tests.Settings;

public sealed class SettingsSaveBehaviorTests : IDisposable
{
    private readonly bool _previousMotion = MotionPreferences.UserReducedMotion;
    private readonly ConfigDiagnosticListener _configDiagnostics = new();

    public SettingsSaveBehaviorTests()
    {
        if (Application.Current is null) new Application();
        Trace.Listeners.Add(_configDiagnostics);
    }

    public void Dispose()
    {
        Trace.Listeners.Remove(_configDiagnostics);
        _configDiagnostics.Dispose();
        MotionPreferences.UserReducedMotion = _previousMotion;
    }

    private static (SettingsPageViewModel Vm, PathService Paths, ControlledConnectivity Network) NewVm(
        SteamOptions? startup = null)
    {
        startup ??= new SteamOptions();
        var paths = new PathService(PathMode.Portable, TestScratch.NewDir("swdm_settings_save_"));
        var network = new ControlledConnectivity(startup.Proxy, startup.CustomProxyUrl);
        return (new SettingsPageViewModel(paths, network, new ThemeService(), startup,
            updateManager: new NoUpdates(), configStore: new ConfigStore(paths)), paths, network);
    }

    [WpfFact]
    public async Task Appearance_Only_Save_Is_Immediate_Persists_Reduced_Motion_And_Does_Not_Probe()
    {
        var (vm, paths, network) = NewVm();
        network.Probe = _ => throw new InvalidOperationException("Appearance must not probe the network.");
        Assert.True(new ConfigStore(paths).UpdateSection("Unrelated", new { Keep = "preserved" }).IsOk);
        vm.ReducedMotion = true;
        vm.Theme = SwdmTheme.Light;

        var save = vm.SaveAsync();

        Assert.True(save.IsCompletedSuccessfully);
        await save;
        Assert.Equal(0, network.SwitchCalls);
        Assert.Equal("设置已保存。", vm.ValidationMessage);
        Assert.False(vm.IsSaving);
        using var json = JsonDocument.Parse(File.ReadAllText(paths.ConfigFile));
        Assert.True(json.RootElement.GetProperty("Appearance").GetProperty("ReducedMotion").GetBoolean());
        Assert.Equal("Light", json.RootElement.GetProperty("Appearance").GetProperty("Theme").GetString());
        Assert.Equal("preserved", json.RootElement.GetProperty("Unrelated").GetProperty("Keep").GetString());
        await vm.SaveAsync();
        Assert.Equal(0, network.SwitchCalls);
    }

    [WpfFact]
    public async Task Loading_Is_Clean_And_Actual_Edits_Replace_Saved_Feedback()
    {
        var (vm, paths, network) = NewVm();
        Assert.Equal(string.Empty, vm.ValidationMessage);
        Action[] edits =
        [
            () => vm.Theme = vm.Theme == SwdmTheme.Light ? SwdmTheme.Dark : SwdmTheme.Light,
            () => vm.ReducedMotion = !vm.ReducedMotion,
            () => vm.UserName = "edited-account",
            () => vm.SteamCmdDirectory = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            () => vm.ProxyMode = ProxyMode.Direct,
            () => vm.CustomProxyUrl = "http://127.0.0.1:7897",
        ];
        foreach (var edit in edits)
        {
            await vm.SaveAsync();
            Assert.StartsWith("设置已保存。", vm.ValidationMessage);
            edit();
            Assert.Contains("未保存", vm.ValidationMessage);
            Assert.DoesNotContain("设置已保存", vm.ValidationMessage);
        }
        await vm.SaveAsync();
        var persisted = File.ReadAllText(paths.ConfigFile);
        var feedback = vm.ValidationMessage;
        vm.Theme = vm.Theme;
        vm.ReducedMotion = vm.ReducedMotion;
        vm.UserName = vm.UserName;
        vm.SteamCmdDirectory = vm.SteamCmdDirectory;
        vm.ProxyMode = vm.ProxyMode;
        vm.CustomProxyUrl = vm.CustomProxyUrl;
        Assert.Equal(feedback, vm.ValidationMessage);
        var probes = network.SwitchCalls;
        await vm.SaveAsync();
        Assert.Equal(persisted, File.ReadAllText(paths.ConfigFile));
        Assert.Equal(feedback, vm.ValidationMessage);
        Assert.Equal(probes, network.SwitchCalls);
    }

    [WpfFact]
    public async Task Theme_Edited_During_Probe_Remains_Unsaved_Until_Next_Save()
    {
        var (vm, paths, network) = NewVm();
        var probe = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        network.Probe = ct => probe.Task.WaitAsync(ct);
        vm.ProxyMode = ProxyMode.Direct;
        vm.Theme = SwdmTheme.Dark;
        var first = vm.SaveAsync();
        try
        {
            Assert.True(vm.IsSaving);
            vm.Theme = SwdmTheme.Light;
            Assert.Contains("未保存", vm.ValidationMessage);
            using var snapshot = JsonDocument.Parse(File.ReadAllText(paths.ConfigFile));
            Assert.Equal("Dark", snapshot.RootElement.GetProperty("Appearance").GetProperty("Theme").GetString());
        }
        finally { probe.TrySetResult(true); await first; }
        Assert.Equal(SwdmTheme.Light, vm.Theme);
        Assert.Contains("未保存", vm.ValidationMessage);
        Assert.Contains("先前提交的设置已保存", vm.ValidationMessage);
        Assert.False(vm.IsSaving);
        await vm.SaveAsync();
        Assert.Equal("设置已保存。", vm.ValidationMessage);
        using var saved = JsonDocument.Parse(File.ReadAllText(paths.ConfigFile));
        Assert.Equal("Light", saved.RootElement.GetProperty("Appearance").GetProperty("Theme").GetString());
        Assert.Equal(1, network.SwitchCalls);
    }

    [WpfFact]
    public async Task Only_Changed_Effective_Proxy_Probes_And_Repeated_Saves_Do_Not_Reprobe()
    {
        var (vm, paths, network) = NewVm(new SteamOptions
            { Proxy = ProxyMode.Custom, CustomProxyUrl = "http://127.0.0.1:7897" });
        network.CustomProxyUrl = "http://127.0.0.1:7897/";
        vm.CustomProxyUrl = "  http://127.0.0.1:7897  ";
        await vm.SaveAsync();
        AssertSavedProxy("equivalent custom endpoint", vm, paths, ProxyMode.Custom, "http://127.0.0.1:7897");
        Assert.Equal(0, network.SwitchCalls);
        Assert.Equal(ProxyMode.Custom, network.CurrentProxyMode);
        Assert.Equal("http://127.0.0.1:7897/", network.CustomProxyUrl);

        vm.CustomProxyUrl = "http://127.0.0.1:7898";
        await vm.SaveAsync();
        AssertSavedProxy("changed custom endpoint", vm, paths, ProxyMode.Custom, "http://127.0.0.1:7898");
        Assert.Equal(1, network.SwitchCalls);
        Assert.Equal("http://127.0.0.1:7898", network.CustomProxyUrl);
        await vm.SaveAsync();
        AssertSavedProxy("repeated custom endpoint", vm, paths, ProxyMode.Custom, "http://127.0.0.1:7898");
        Assert.Equal(1, network.SwitchCalls);

        vm.ProxyMode = ProxyMode.Direct;
        await vm.SaveAsync();
        AssertSavedProxy("switch to direct", vm, paths, ProxyMode.Direct, "http://127.0.0.1:7898");
        Assert.Equal(2, network.SwitchCalls);
        Assert.Equal(ProxyMode.Direct, network.CurrentProxyMode);
        Assert.Null(network.CustomProxyUrl);
        vm.CustomProxyUrl = "http://127.0.0.1:7899"; // inactive input is not an effective proxy change.
        await vm.SaveAsync();
        AssertSavedProxy("inactive custom endpoint edit", vm, paths, ProxyMode.Direct, "http://127.0.0.1:7899");
        Assert.Equal(2, network.SwitchCalls);
        Assert.Null(network.CustomProxyUrl);
    }

    private static void AssertSavedProxy(string phase, SettingsPageViewModel vm, PathService paths,
        ProxyMode expectedMode, string expectedSavedUrl)
    {
        Assert.True(vm.ValidationMessage == "设置已保存。", $"{phase}: feedback={vm.ValidationMessage}");
        Assert.False(vm.IsSaving);
        Assert.True(vm.CanSave && vm.SaveCommand.CanExecute(null), $"{phase}: save action was not restored");
        Assert.Equal("保存设置", vm.SaveButtonText);
        Assert.Equal(expectedMode, vm.ProxyMode);
        using var saved = JsonDocument.Parse(File.ReadAllText(paths.ConfigFile));
        var steam = saved.RootElement.GetProperty("Steam");
        Assert.Equal(expectedMode.ToString(), steam.GetProperty("Proxy").GetString());
        Assert.Equal(expectedSavedUrl, steam.GetProperty("CustomProxyUrl").GetString());
        var appearance = saved.RootElement.GetProperty("Appearance");
        Assert.Equal(vm.Theme.ToString(), appearance.GetProperty("Theme").GetString());
        Assert.Equal(vm.ReducedMotion, appearance.GetProperty("ReducedMotion").GetBoolean());
        Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
    }

    private sealed class ConfigDiagnosticListener : TraceListener
    {
        public override void Write(string? message) { }
        public override void WriteLine(string? message) { }
        public override void TraceEvent(TraceEventCache? eventCache, string source, TraceEventType eventType,
            int id, string? format, params object?[]? args)
        {
            if (format?.StartsWith("ConfigStore ", StringComparison.Ordinal) == true)
                Console.WriteLine("[CONFIG-IO] " + string.Format(CultureInfo.InvariantCulture, format, args ?? []));
        }
    }

    [WpfFact]
    public async Task Held_Probe_Disables_Real_Save_Button_And_Blocks_Double_Submission()
    {
        var (vm, paths, network) = NewVm();
        var probe = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        network.Probe = ct => probe.Task.WaitAsync(ct);
        vm.ProxyMode = ProxyMode.Direct;
        var button = ProductionSaveButton(vm);
        var window = new Window
        {
            Content = button, Width = 240, Height = 110,
            ShowActivated = false, ShowInTaskbar = false,
        };
        try
        {
            window.Show();
            // WPF resolves DataContext bindings at dispatcher DataBind priority. Exercise
            // a loaded production button, then let the same binding work run as in the app.
            await Dispatcher.Yield(DispatcherPriority.Background);
            Assert.True(button.IsVisible);
            Assert.True(button.IsEnabled);
            Assert.Equal("保存设置", button.Content);
            var first = vm.SaveAsync();
            try
            {
                await Dispatcher.Yield(DispatcherPriority.Background);
                Assert.True(vm.IsSaving);
                Assert.False(vm.SaveCommand.CanExecute(null));
                Assert.False(button.IsEnabled);
                Assert.True(button.IsVisible);
                Assert.Equal("正在保存…", button.Content);
                Assert.Equal("SettingsPage_SaveButton", AutomationProperties.GetAutomationId(button));
                var persisted = File.ReadAllBytes(paths.ConfigFile);
                await vm.SaveAsync();
                vm.SaveCommand.Execute(null); // RelayCommand.Execute itself does not guard CanExecute.
                Assert.Equal(1, network.SwitchCalls);
                Assert.Equal(persisted, File.ReadAllBytes(paths.ConfigFile));
                vm.UserName = "unsaved-during-probe";
            }
            finally { probe.TrySetResult(true); await first; }
            await Dispatcher.Yield(DispatcherPriority.Background);
            Assert.False(vm.IsSaving);
            Assert.True(vm.SaveCommand.CanExecute(null));
            Assert.True(button.IsEnabled);
            Assert.Equal("保存设置", button.Content);
            Assert.Contains("未保存", vm.ValidationMessage);
            using var json = JsonDocument.Parse(File.ReadAllText(paths.ConfigFile));
            Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("Steam").GetProperty("AccountName").ValueKind);
        }
        finally { window.Close(); }
    }

    [WpfFact]
    public async Task Restart_Message_Uses_Immutable_Startup_Snapshot_And_Only_Pending_Fields()
    {
        var startup = new SteamOptions { AccountName = "initial-account" };
        var (vm, _, network) = NewVm(startup);
        vm.UserName = "changed-account";
        await vm.SaveAsync();
        Assert.Contains("账号将在重启后生效", vm.ValidationMessage);
        Assert.DoesNotContain("SteamCMD", vm.ValidationMessage);
        startup.AccountName = "changed-account"; // mutating the original options must not erase restart debt.
        vm.ReducedMotion = true;
        await vm.SaveAsync();
        Assert.Contains("账号将在重启后生效", vm.ValidationMessage);

        vm.UserName = " initial-account ";
        await vm.SaveAsync();
        Assert.Equal("设置已保存。", vm.ValidationMessage);
        Assert.Equal(0, network.SwitchCalls);
    }

    [WpfFact]
    public async Task Existing_Executable_Change_Only_Reports_Path_Restart_And_Revert_Clears_It()
    {
        var (vm, _, network) = NewVm();
        vm.SteamCmdDirectory = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        Assert.True(File.Exists(vm.SteamCmdDirectory));
        await vm.SaveAsync();
        Assert.Contains("SteamCMD 路径将在重启后生效", vm.ValidationMessage);
        Assert.DoesNotContain("账号", vm.ValidationMessage);
        vm.SteamCmdDirectory = string.Empty;
        await vm.SaveAsync();
        Assert.Equal("设置已保存。", vm.ValidationMessage);
        Assert.Equal(0, network.SwitchCalls);
    }

    [WpfFact]
    public async Task Probe_Failure_And_Cancellation_Keep_Saved_Fact_And_Release_Busy_State()
    {
        foreach (var cancelled in new[] { false, true })
        {
            var (vm, paths, network) = NewVm();
            vm.ProxyMode = ProxyMode.Direct;
            vm.ReducedMotion = true;
            network.Probe = _ => cancelled
                ? Task.FromCanceled(new CancellationToken(canceled: true))
                : Task.FromException(new IOException("Network refresh failed after persistence."));
            await vm.SaveAsync();
            Assert.False(vm.IsSaving);
            Assert.True(vm.CanSave && vm.SaveCommand.CanExecute(null));
            Assert.Contains("设置已保存", vm.ValidationMessage);
            Assert.DoesNotContain("保存失败", vm.ValidationMessage);
            Assert.Contains(cancelled ? "已取消" : "重新探测失败", vm.ValidationMessage);
            using var json = JsonDocument.Parse(File.ReadAllText(paths.ConfigFile));
            Assert.Equal("Direct", json.RootElement.GetProperty("Steam").GetProperty("Proxy").GetString());
            Assert.True(json.RootElement.GetProperty("Appearance").GetProperty("ReducedMotion").GetBoolean());
            await vm.SaveAsync(); // the runtime proxy was already applied; no second slow probe.
            Assert.Equal(1, network.SwitchCalls);
            Assert.Equal("设置已保存。", vm.ValidationMessage);
        }
    }

    [WpfFact]
    public async Task Validation_Write_Failure_And_PreCancelled_Save_All_Release_Busy_State()
    {
        var (vm, paths, network) = NewVm();
        vm.ProxyMode = ProxyMode.Custom;
        await vm.SaveAsync();
        Assert.Contains("必填", vm.ValidationMessage);
        Assert.False(vm.IsSaving);
        Assert.False(File.Exists(paths.ConfigFile));
        vm.ProxyMode = ProxyMode.Direct;
        Assert.True(new ConfigStore(paths).UpdateSection("Unrelated", new { Keep = true }).IsOk);
        var original = File.ReadAllBytes(paths.ConfigFile);
        using (var hold = new FileStream(paths.ConfigFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await vm.SaveAsync();
            Assert.Contains("保存失败", vm.ValidationMessage);
            Assert.False(vm.IsSaving);
            Assert.True(vm.SaveCommand.CanExecute(null));
            Assert.Equal(0, network.SwitchCalls);
        }
        await vm.SaveAsync(new CancellationToken(canceled: true));
        Assert.Equal("保存已取消。", vm.ValidationMessage);
        Assert.False(vm.IsSaving);
        Assert.Equal(original, File.ReadAllBytes(paths.ConfigFile));
        await vm.SaveAsync();
        Assert.Equal("设置已保存。", vm.ValidationMessage);
        Assert.Equal(1, network.SwitchCalls);
    }

    private static Button ProductionSaveButton(SettingsPageViewModel vm)
    {
        var document = XDocument.Load(Path.Combine(TestProjectPaths.AppSource, "Ui", "Pages", "Settings", "SettingsPage.xaml"));
        var markup = document.Descendants().Single(element =>
            (string?)element.Attribute("AutomationProperties.AutomationId") == "SettingsPage_SaveButton");
        var button = (Button)XamlReader.Parse(new XElement(markup).ToString());
        foreach (var name in new[] { "Common", "Controls", "Dark" })
            button.Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{name}.xaml", UriKind.Absolute) });
        button.DataContext = vm;
        button.Measure(new Size(160, 50));
        button.Arrange(new Rect(0, 0, 160, 50));
        return button;
    }

    private sealed class ControlledConnectivity(ProxyMode mode, string? url) : IConnectivityController
    {
        public int SwitchCalls { get; private set; }
        public ProxyMode CurrentProxyMode { get; set; } = mode;
        public string? CustomProxyUrl { get; set; } = url;
        public Func<CancellationToken, Task>? Probe { get; set; }
        public event EventHandler? ProxyModeChanged { add { } remove { } }
        public Task RefreshAsync(CancellationToken ct = default) => throw new InvalidOperationException("Unexpected direct refresh.");
        public Task SwitchProxyModeAsync(ProxyMode newMode, string? newUrl, CancellationToken ct = default)
        {
            SwitchCalls++;
            CurrentProxyMode = newMode;
            CustomProxyUrl = newUrl;
            return Probe?.Invoke(ct) ?? Task.CompletedTask;
        }
    }

    private sealed class NoUpdates : IUpdateManager
    {
        public bool IsVelopackInstalled => false;
        public Version? CurrentVersion => null;
        public Task<UpdateInfo?> CheckForUpdatesAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task DownloadUpdatesAsync(UpdateInfo info, IProgress<int>? progress = null, CancellationToken ct = default) => throw new NotSupportedException();
        public Task ApplyUpdatesAsync(UpdateInfo info, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
