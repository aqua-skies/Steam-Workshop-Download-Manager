using System.Globalization;
using System.Security.Cryptography;
using Swdm2.Core.Domain;
using Swdm2.Core.Paths;
using Xunit;

namespace Swdm2.Steam.Tests.SteamCmd;

/// <summary>Owned evidence and strict input validation for real SteamCMD tests.</summary>
internal sealed class OnlineSteamCmdFixture
{
    private readonly object _gate = new();
    public string Root { get; }
    public string? ConfiguredExe { get; }
    public IPathService Paths { get; }

    public OnlineSteamCmdFixture(string prefix, bool allowReuse)
    {
        var parent = Environment.GetEnvironmentVariable("SWDM2_ASCII_ROOT");
        if (string.IsNullOrWhiteSpace(parent)) parent = Path.Combine(Path.GetTempPath(), "swdm2-online-evidence");
        // Fresh-deployment tests deliberately ignore the optional reuse input.
        ConfiguredExe = allowReuse ? ReadConfiguredExe(parent) : null;
        Root = Path.GetFullPath(Path.Combine(parent, prefix + "-" + Guid.NewGuid().ToString("N")));
        Assert.True(Root.All(c => c <= 127), "Set SWDM2_ASCII_ROOT to a writable ASCII evidence directory.");
        Directory.CreateDirectory(Root);
        Paths = new EvidencePaths(Root);
    }

    public void Diag(string line)
    {
        lock (_gate)
        {
            var text = $"{DateTimeOffset.UtcNow:O} DIAG {line}";
            Console.WriteLine(text);
            File.AppendAllText(Path.Combine(Root, "diagnostic.log"), text + Environment.NewLine);
        }
    }

    public static (AppId App, PublishedFileId Item) Identity()
    {
        var app = Environment.GetEnvironmentVariable("SWDM2_ONLINE_APP_ID");
        var item = Environment.GetEnvironmentVariable("SWDM2_ONLINE_ITEM_ID");
        if (app is null && item is null) return (new AppId(4000), new PublishedFileId(135509255));
        Assert.True(app is not null && item is not null, "SWDM2_ONLINE_APP_ID and SWDM2_ONLINE_ITEM_ID must be supplied together.");
        Assert.True(int.TryParse(app, NumberStyles.None, CultureInfo.InvariantCulture, out var appValue) && appValue > 0, "Invalid online AppId.");
        Assert.True(ulong.TryParse(item, NumberStyles.None, CultureInfo.InvariantCulture, out var itemValue) && itemValue > 0, "Invalid online workshop ID.");
        return (new AppId(appValue), new PublishedFileId(itemValue));
    }

    public static TimeSpan DeploymentDeadline()
    {
        var value = Environment.GetEnvironmentVariable("SWDM2_ONLINE_DEPLOY_TIMEOUT_SECONDS");
        if (value is null) return TimeSpan.FromMinutes(4);
        Assert.True(int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            && seconds is > 0 and <= 3600, "SWDM2_ONLINE_DEPLOY_TIMEOUT_SECONDS must be between 1 and 3600 seconds.");
        return TimeSpan.FromSeconds(seconds);
    }

    private static string? ReadConfiguredExe(string evidenceBase)
    {
        var value = Environment.GetEnvironmentVariable("SWDM2_ONLINE_STEAMCMD_EXE");
        if (value is null) return null;
        Assert.True(Path.IsPathFullyQualified(value) && value.All(c => c <= 127) && File.Exists(value),
            "SWDM2_ONLINE_STEAMCMD_EXE must be an explicit existing absolute ASCII executable path.");
        var exe = Path.GetFullPath(value);
        var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(evidenceBase)) + Path.DirectorySeparatorChar;
        Assert.True(exe.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal),
            "Reused SteamCMD must remain inside SWDM2_ASCII_ROOT test evidence, never a user installation.");
        Assert.Equal("steamcmd.exe", Path.GetFileName(exe), ignoreCase: true);
        var deploymentRoot = Path.GetDirectoryName(exe)!;
        Assert.True(File.Exists(Path.Combine(deploymentRoot, "steamcmd.fingerprint.json"))
            && File.Exists(Path.Combine(deploymentRoot, "..", "diagnostic.log")),
            "Reused executable must come from a retained real test deployment.");
        return exe;
    }

    public void WriteLandedEvidence(string content)
    {
        var files = Directory.Exists(content) ? Directory.GetFiles(content, "*", SearchOption.AllDirectories) : Array.Empty<string>();
        var rows = new List<string> { "relative-path\tbytes\tsha256" };
        foreach (var file in files.OrderBy(file => file, StringComparer.Ordinal))
        {
            using var stream = File.OpenRead(file);
            var hash = Convert.ToHexString(SHA256.HashData(stream));
            rows.Add($"{Path.GetRelativePath(content, file)}\t{stream.Length}\t{hash}");
            Diag($"landedFile={file}; bytes={stream.Length}; sha256={hash}");
        }
        File.WriteAllLines(Path.Combine(Root, "landed-files.tsv"), rows);
        Diag($"landedCount={files.Length}; landedBytes={files.Sum(file => new FileInfo(file).Length)}");
    }

    public void RetainEvidence()
    {
        File.WriteAllLines(Path.Combine(Root, "retained-files.txt"),
            Directory.GetFiles(Root, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(Root, file)));
        Diag($"evidence retained; root={Root}");
    }

    private sealed class EvidencePaths(string root) : IPathService
    {
        public string Root => root;
        public PathMode Mode => PathMode.Portable;
        public string SteamCmdDirectory => Path.Combine(root, "steamcmd");
        public string WorkshopContent(AppId app) => Path.Combine(root, "content", app.Value.ToString(CultureInfo.InvariantCulture));
        public string DownloadStaging(DownloadTaskId taskId) => Path.Combine(root, "staging", taskId.Value.ToString());
        public string LogDirectory => Path.Combine(root, "logs");
        public string ConfigFile => Path.Combine(root, "config.json");
        public string CredentialsFile => Path.Combine(root, "credentials.bin");
        public void EnsureDirectories() { }
    }
}
