using System.Diagnostics;
using Swdm2.Core.Options;
using Swdm2.Steam.SteamCmd;
using Swdm2.Steam.Web;
using Xunit;

namespace Swdm2.Steam.Tests.SteamCmd;

/// <summary>Real anonymous download: Success, native content and sweep deviation are all required.</summary>
[Trait("Category", "Online")]
public sealed class SteamCmdRunnerOnlineTests
{
    [Fact]
    public async Task Online_Download_Anonymous_Mod_Success_Sweep_Deviation_Below_10Pct()
    {
        if (Environment.GetEnvironmentVariable("SWDM2_SKIP_ONLINE") == "1")
        {
            Console.WriteLine("[ONLINE-SKIP] SWDM2_SKIP_ONLINE=1; no real download validated.");
            return;
        }

        var (app, item) = OnlineSteamCmdFixture.Identity();
        var fixture = new OnlineSteamCmdFixture("runner-sweep", allowReuse: true);
        var install = Path.Combine(fixture.Root, "install");
        var content = Path.Combine(install, "steamapps", "workshop", "content", app.ToString(), item.ToString());
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        var watch = Stopwatch.StartNew();
        fixture.Diag($"test={GetType().FullName}.{nameof(Online_Download_Anonymous_Mod_Success_Sweep_Deviation_Below_10Pct)}; app={app}; item={item}; anonymous=true; deadlineSeconds=240");
        fixture.Diag($"deploymentSource={(fixture.ConfiguredExe is null ? "fresh official ZIP and process probe" : "retained test executable and production process probe")}; configuredExe={fixture.ConfiguredExe}; nativeContent={content}");
        try
        {
            var deployer = new SteamCmdDeployer(fixture.Paths,
                new SteamHttpClientFactory(new SteamOptions { Proxy = ProxyMode.SystemProxy }),
                new SteamCmdProcessProbe(diagnostic: d => fixture.Diag(
                    $"SteamCmdProbe Stage={d.Stage}; ExitCode={d.ExitCode}; BannerDetected={d.BannerDetected}; ExceptionType={d.ExceptionType}; NativeErrorCode={d.NativeErrorCode}")),
                configuredExePath: fixture.ConfiguredExe);
            var deployed = await deployer.EnsureAsync(deadline.Token);
            fixture.Diag($"deploymentIsOk={deployed.IsOk}; error={deployed.Error}; exe={deployed.Value?.ExePath}; version={deployed.Value?.Version}");
            Assert.True(deployed.IsOk, $"Real deployment failed: {deployed.Error}; evidence={fixture.Root}");
            Assert.NotNull(deployed.Value);
            var request = new SteamCmdRunRequest(item, app, deployed.Value!.ExePath, install);
            var result = await new SteamCmdRunner().DownloadAsync(request, new ConsoleProgress(fixture), deadline.Token);
            fixture.Diag($"runnerIsOk={result.IsOk}; outcome={result.Value?.Outcome}; error={result.Error}; bytes={result.Value?.BytesDone}; estimated={result.Value?.EstimatedBytes}; product={result.Value?.ProductPath}; message={result.Value?.Message}; elapsedSeconds={watch.Elapsed.TotalSeconds:F1}; cancelled={deadline.IsCancellationRequested}");
            Assert.True(result.IsOk, $"Real runner failed: {result.Error}; evidence={fixture.Root}");
            Assert.NotNull(result.Value);
            var run = result.Value!;
            Assert.True(run.Outcome == SteamCmdOutcome.Success,
                $"Expected Success, actual={run.Outcome}; message={run.Message}; evidence={fixture.Root}");
            Assert.True(run.BytesDone > 0, "Success must report positive bytes.");
            Assert.True(Math.Abs(run.EstimatedBytes - run.BytesDone) <= run.BytesDone * 0.10 + 1,
                $"M2 deviation <10%: estimated={run.EstimatedBytes} actual={run.BytesDone}");
            Assert.Equal(Path.GetFullPath(content), Path.GetFullPath(run.ProductPath), ignoreCase: OperatingSystem.IsWindows());
            Assert.True(Directory.Exists(content), $"Native item directory missing: {content}");
            var files = Directory.GetFiles(content, "*", SearchOption.AllDirectories);
            Assert.NotEmpty(files);
            Assert.True(files.Sum(file => new FileInfo(file).Length) > 0, "Native downloaded files must contain bytes.");
            fixture.Diag($"outcome=Success; deviationPct={Math.Abs(run.EstimatedBytes - run.BytesDone) * 100.0 / run.BytesDone:F1}; files={files.Length}");
        }
        catch (OperationCanceledException ex) when (deadline.IsCancellationRequested)
        {
            fixture.Diag($"outcome=TotalDeadlineExpired; elapsedSeconds={watch.Elapsed.TotalSeconds:F1}");
            throw new TimeoutException("Real deployment/download exceeded its four-minute total deadline.", ex);
        }
        catch (Exception ex)
        {
            fixture.Diag($"outcome=Failed; exception={ex.GetType().Name}; message={ex.Message}; elapsedSeconds={watch.Elapsed.TotalSeconds:F1}");
            throw;
        }
        finally
        {
            fixture.WriteLandedEvidence(content);
            fixture.RetainEvidence();
        }
    }

    private sealed class ConsoleProgress(OnlineSteamCmdFixture fixture) : IProgress<SteamCmdProgress>
    {
        public void Report(SteamCmdProgress value)
            => fixture.Diag($"progressPercent={value.Percent}; estimatedBytes={value.BytesEstimated}; message={value.Message}");
    }
}
