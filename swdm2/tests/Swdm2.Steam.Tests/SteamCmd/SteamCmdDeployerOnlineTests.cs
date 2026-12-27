using System.Diagnostics;
using Swdm2.Core.Options;
using Swdm2.Steam.SteamCmd;
using Swdm2.Steam.Web;
using Xunit;

namespace Swdm2.Steam.Tests.SteamCmd;

/// <summary>Fresh official ZIP deployment and real process probe, followed by an idempotent second ensure.</summary>
[Trait("Category", "Online")]
public sealed class SteamCmdDeployerOnlineTests
{
    [Fact]
    public async Task Online_Deploy_Real_Zip_Probe_Parses_Banner_Version()
    {
        if (Environment.GetEnvironmentVariable("SWDM2_SKIP_ONLINE") == "1")
        {
            Console.WriteLine("[ONLINE-SKIP] SWDM2_SKIP_ONLINE=1; no fresh deployment validated.");
            return;
        }

        var timeout = OnlineSteamCmdFixture.DeploymentDeadline();
        var fixture = new OnlineSteamCmdFixture("deployer-fresh", allowReuse: false);
        using var deadline = new CancellationTokenSource(timeout);
        var watch = Stopwatch.StartNew();
        var deployer = new SteamCmdDeployer(fixture.Paths,
            new SteamHttpClientFactory(new SteamOptions { Proxy = ProxyMode.SystemProxy }), new SteamCmdProcessProbe());
        fixture.Diag($"test={GetType().FullName}.{nameof(Online_Deploy_Real_Zip_Probe_Parses_Banner_Version)}; deploymentSource=fresh official ZIP and process probe; officialZip={SteamCmdDeployer.OfficialZipUrl}; deadlineSeconds={timeout.TotalSeconds}; optionalExecutableReuse=ignored");
        try
        {
            Assert.False(Directory.Exists(fixture.Paths.SteamCmdDirectory), "Fresh deployment must start without a previous engine directory.");
            var result = await deployer.EnsureAsync(deadline.Token);
            fixture.Diag($"ensure=1; isOk={result.IsOk}; error={result.Error}; exe={result.Value?.ExePath}; version={result.Value?.Version}; elapsedSeconds={watch.Elapsed.TotalSeconds:F1}");
            Assert.True(result.IsOk, $"Fresh real deployment failed: {result.Error}; evidence={fixture.Root}");
            Assert.NotNull(result.Value);
            var deployment = result.Value!;
            Assert.True(File.Exists(deployment.ExePath), "Real executable must exist.");
            Assert.Equal(Path.Combine(fixture.Paths.SteamCmdDirectory, "steamcmd.exe"), deployment.ExePath,
                ignoreCase: OperatingSystem.IsWindows());
            Assert.Matches(@"^\d+$", deployment.Version);
            Assert.Matches(@"^[0-9A-Fa-f]{64}$", deployment.ZipSha256);
            Assert.True(deployment.ZipBytes > 0, "Fresh deployment must retain its real ZIP baseline.");
            File.WriteAllLines(Path.Combine(fixture.Root, "deployment.tsv"), new[]
            {
                "exe\tversion\tzip-bytes\tzip-sha256",
                $"{deployment.ExePath}\t{deployment.Version}\t{deployment.ZipBytes}\t{deployment.ZipSha256}"
            });

            var second = await deployer.EnsureAsync(deadline.Token);
            fixture.Diag($"ensure=2; isOk={second.IsOk}; error={second.Error}; exe={second.Value?.ExePath}; version={second.Value?.Version}; elapsedSeconds={watch.Elapsed.TotalSeconds:F1}");
            Assert.True(second.IsOk, $"Idempotent real deployment failed: {second.Error}; evidence={fixture.Root}");
            Assert.NotNull(second.Value);
            Assert.Equal(deployment.ExePath, second.Value!.ExePath);
            Assert.Equal(deployment.Version, second.Value.Version);
            Assert.Equal(deployment.ZipSha256, second.Value.ZipSha256);
            Assert.Equal(deployment.ZipBytes, second.Value.ZipBytes);
            Assert.Equal(deployment.RecordedAtUtc, second.Value.RecordedAtUtc);
            fixture.Diag($"outcome=Success; freshDeployment=true; idempotentSecondEnsure=true; zipBytes={deployment.ZipBytes}; zipSha256={deployment.ZipSha256}");
        }
        catch (OperationCanceledException ex) when (deadline.IsCancellationRequested)
        {
            fixture.Diag($"outcome=TotalDeadlineExpired; elapsedSeconds={watch.Elapsed.TotalSeconds:F1}");
            throw new TimeoutException($"Fresh deployment and idempotent ensure exceeded their {timeout.TotalSeconds:F0}-second total deadline.", ex);
        }
        catch (Exception ex)
        {
            fixture.Diag($"outcome=Failed; exception={ex.GetType().Name}; message={ex.Message}; elapsedSeconds={watch.Elapsed.TotalSeconds:F1}");
            throw;
        }
        finally
        {
            fixture.RetainEvidence();
        }
    }
}
