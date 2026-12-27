using Swdm2.Steam.SteamCmd;
using Xunit;

namespace Swdm2.Steam.Tests.SteamCmd;

public sealed class SteamCmdNativeProgressProbeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "native-stage-test-" + Guid.NewGuid().ToString("N"));
    private string Log => Path.Combine(_root, "content_log.txt");
    private string WorkshopLog => Path.Combine(_root, "workshop_log.txt");
    private const string Request = "[2026-12-07 00:04:29] [AppID 4000] Download item 135509255 requested by app\n";
    private const string Start = "[2026-12-07 00:04:29] [AppID 4000] Starting Workshop download job (requested item 135509255 )\n";
    private const string Context = "AppID 4000 Workshop update changed : Running Update,Downloading,Staging,\n";
    private const string Rate = "Current download rate: 0.012 Mbps\n";

    public SteamCmdNativeProgressProbeTests() => Directory.CreateDirectory(_root);
    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Stdout_Without_Complete_Item_Line_Is_Diagnosed_Without_Removing_Identity_Gate()
    {
        var probe = new SteamCmdNativeProgressProbe(Log, 4000, 135509255);
        File.WriteAllText(Log, Context + Rate);
        // No completed stdout item line: native app context alone does not establish item identity.
        Assert.False(probe.Sample(false));
        Assert.Equal(2, probe.NewLines);
        Assert.Equal("item-context-missing", probe.Recognition);
        Assert.False(probe.Sample(true)); // Consumed rate is not replayed after stdout catches up.
        Assert.Equal(0, probe.NewLines);
        File.AppendAllText(Log, Rate);
        Assert.True(probe.Sample(true));
        Assert.Equal("positive-rate", probe.Recognition);
    }

    [Fact]
    public void Old_Data_Other_Item_And_Self_Update_Context_Do_Not_Extend_Liveness()
    {
        File.WriteAllText(Log, Context + Rate);
        var probe = new SteamCmdNativeProgressProbe(Log, 4000, 135509255);
        Assert.False(probe.Sample(true));
        File.AppendAllText(Log, Rate); // Prior-run context is not inherited.
        Assert.False(probe.Sample(true));
        File.AppendAllText(Log, "AppID 5000 Workshop update changed : Downloading,\n" + Rate);
        Assert.False(probe.Sample(true));
        File.AppendAllText(Log, "Validating active workshop item 999 ...\n" + Context + Rate);
        Assert.False(probe.Sample(true));
        Assert.Equal("other-item", probe.Recognition);
    }

    [Fact]
    public void Zero_Rate_And_Preallocation_Are_Not_Native_Transfer_Activity()
    {
        var probe = new SteamCmdNativeProgressProbe(Log, 4000, 135509255);
        File.WriteAllText(Log, Context + "AppID 4000 preallocated 1 files (7 MB)\nCurrent download rate: 0.000 Mbps\n");
        Assert.False(probe.Sample(true));
        Assert.Equal("zero-rate", probe.Recognition);
    }

    [Fact]
    public void Cancelled_Sample_Does_Not_Read_Or_Report_Late_Activity()
    {
        var probe = new SteamCmdNativeProgressProbe(Log, 4000, 135509255);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        File.WriteAllText(Log, Context + Rate);
        Assert.False(probe.Sample(true, cancellation.Token));
        Assert.Equal(0, probe.NewLines);
        Assert.Equal("cancelled", probe.Recognition);
        File.AppendAllText(Log, Rate);
        Assert.False(probe.Sample(true, cancellation.Token));
        Assert.Equal(0, probe.NewLines);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Exact_New_Native_Request_Allows_Rate_Before_Stdout_Newline(bool useStart)
    {
        var probe = new SteamCmdNativeProgressProbe(Log, 4000, 135509255);
        File.WriteAllText(WorkshopLog, useStart ? Start : Request);
        File.WriteAllText(Log, Context + Rate);
        Assert.True(probe.Sample(false)); // stdout has not supplied a complete item line.
        Assert.Equal("positive-rate", probe.Recognition);
        Assert.False(probe.Sample(false)); // Neither identity nor a previous rate replays.
        File.AppendAllText(Log, "Current download rate: 0.000 Mbps\n");
        Assert.False(probe.Sample(false));
    }

    [Fact]
    public void Other_Item_Revokes_New_Native_Identity()
    {
        var probe = new SteamCmdNativeProgressProbe(Log, 4000, 135509255);
        File.WriteAllText(WorkshopLog, Request);
        File.WriteAllText(Log, Context + Rate);
        Assert.True(probe.Sample(false));
        File.AppendAllText(WorkshopLog, "[AppID 4000] Starting Workshop download job (requested item 999 )\n");
        File.AppendAllText(Log, Rate);
        Assert.False(probe.Sample(true)); // Even old stdout identity cannot override a new foreign job.
        Assert.Equal("other-item", probe.Recognition);
        File.AppendAllText(WorkshopLog, Start);
        File.AppendAllText(Log, Rate);
        Assert.True(probe.Sample(false));
        File.AppendAllText(WorkshopLog, "[AppID 5000] Download item 135509255 requested by app\n");
        File.AppendAllText(Log, Rate);
        Assert.False(probe.Sample(false));
    }

    [Fact]
    public void Baseline_And_Partial_Request_Cannot_Authorize_New_Rates()
    {
        File.WriteAllText(WorkshopLog, Request);
        var probe = new SteamCmdNativeProgressProbe(Log, 4000, 135509255);
        File.WriteAllText(Log, Context + Rate);
        Assert.False(probe.Sample(false));
        File.AppendAllText(WorkshopLog, Start.TrimEnd('\n'));
        File.AppendAllText(Log, Rate);
        Assert.False(probe.Sample(false));
        File.AppendAllText(WorkshopLog, "\n");
        File.AppendAllText(Log, Rate);
        Assert.True(probe.Sample(false)); // The new full line is now available.
    }

    [Fact]
    public void Truncated_Identity_Log_Revokes_And_Does_Not_Replay_Replacement()
    {
        var probe = new SteamCmdNativeProgressProbe(Log, 4000, 135509255);
        File.WriteAllText(WorkshopLog, Request + Start);
        File.WriteAllText(Log, Context + Rate);
        Assert.True(probe.Sample(false));
        File.WriteAllText(WorkshopLog, Request); // Shorter replacement is not new authorization.
        File.AppendAllText(Log, Rate);
        Assert.False(probe.Sample(false));
        File.AppendAllText(Log, Rate);
        Assert.False(probe.Sample(false));
    }

    [Fact]
    public void Baseline_Partial_Line_Completion_And_Identity_Alone_Do_Not_Revive_Old_Content()
    {
        File.WriteAllText(WorkshopLog, Request.TrimEnd('\n'));
        File.WriteAllText(Log, Context + Rate);
        var probe = new SteamCmdNativeProgressProbe(Log, 4000, 135509255);
        File.AppendAllText(WorkshopLog, "\n");
        File.AppendAllText(Log, Context + Rate);
        Assert.False(probe.Sample(false)); // Completing an old partial line cannot grant identity.
        File.AppendAllText(WorkshopLog, Start);
        Assert.False(probe.Sample(false)); // Identity itself does not count as activity.
        File.AppendAllText(Log, Rate);
        Assert.True(probe.Sample(false));
    }
}
