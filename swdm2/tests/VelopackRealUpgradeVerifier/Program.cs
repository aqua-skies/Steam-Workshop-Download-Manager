using System.Security.Cryptography;
using System.Text.Json;
using Velopack;
using Velopack.Locators;

if (args.Length != 5)
{
    Console.Error.WriteLine("Usage: VelopackRealUpgradeVerifier.exe <installRoot> <localFeedDir> <evidenceDir> <currentSemVer> <targetSemVer>");
    return 2;
}

var evidence = new Dictionary<string, object?>
{
    ["startedUtc"] = DateTimeOffset.UtcNow,
    ["status"] = "Failed",
    ["channel"] = "win",
    ["velopackPinnedVersion"] = "1.2.161"
};
string? evidenceDir = null;
using var cancellation = new CancellationTokenSource();
ConsoleCancelEventHandler cancel = (_, e) => { e.Cancel = true; cancellation.Cancel(); };
Console.CancelKeyPress += cancel;
void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
string LocalDirectory(string value)
{
    Require(Path.IsPathFullyQualified(value) && !value.StartsWith(@"\\", StringComparison.Ordinal),
        "Directories must be explicit absolute local paths, not URLs or network shares.");
    var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
    for (var directory = new DirectoryInfo(path); directory is not null; directory = directory.Parent)
        if (directory.Exists)
            Require((directory.Attributes & FileAttributes.ReparsePoint) == 0, "Reparse-point directory ancestry is not allowed.");
    return path;
}
bool EqualPath(string left, string right) => string.Equals(
    Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)),
    Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)), StringComparison.OrdinalIgnoreCase);
bool Inside(string path, string parent) => EqualPath(path, parent)
    || path.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

try
{
    var installRoot = LocalDirectory(args[0]);
    var feedDir = LocalDirectory(args[1]);
    var requestedEvidence = LocalDirectory(args[2]);
    Require(Directory.Exists(installRoot) && Directory.Exists(feedDir), "Installation and local feed must already exist.");
    Require(!Inside(requestedEvidence, installRoot) && !Inside(requestedEvidence, feedDir),
        "Evidence must be separate from the installation and feed.");
    Require(!Inside(feedDir, installRoot), "The source feed must be outside the installation.");
    Directory.CreateDirectory(requestedEvidence);
    Require(!File.Exists(Path.Combine(requestedEvidence, "result.json")), "Use a fresh evidence directory; existing evidence will not be overwritten.");
    evidenceDir = requestedEvidence;
    evidence["installRoot"] = installRoot;
    evidence["feedDir"] = feedDir;
    evidence["expectedCurrentSemVer"] = args[3];
    evidence["expectedTargetSemVer"] = args[4];
    var processPath = Environment.ProcessPath ?? throw new InvalidOperationException("Actual process path is unavailable.");
    Require(EqualPath(Path.GetDirectoryName(processPath)!, Path.Combine(installRoot, "current")),
        "Run this apphost EXE from the real installation's current directory, never via dotnet DLL.");
    evidence["processPath"] = processPath;
    cancellation.Token.ThrowIfCancellationRequested();

    // This is the real installed-process locator: no TestVelopackLocator,
    // IProcessImpl override, synthetic version file, or fake installation state.
    var locator = new WindowsVelopackLocator(null, null);
    evidence["locatorRoot"] = locator.RootAppDir;
    evidence["isPortable"] = locator.IsPortable;
    evidence["currentSemVer"] = locator.CurrentlyInstalledVersion?.ToString();
    evidence["packagesDir"] = locator.PackagesDir;
    Require(locator.RootAppDir is not null && EqualPath(locator.RootAppDir, installRoot), "Real locator root does not match the requested installation.");
    Require(!locator.IsPortable, "A portable app is not a real installed-upgrade validation.");
    Require(string.Equals(locator.CurrentlyInstalledVersion?.ToString(), args[3], StringComparison.Ordinal),
        "Real installed full SemVer does not match expected current version.");
    var packagesDir = LocalDirectory(locator.PackagesDir ?? throw new InvalidOperationException("Real package directory unavailable."));
    Require(Inside(packagesDir, installRoot), "Locator package directory is outside the task installation.");
    Require(File.Exists(Path.Combine(feedDir, "releases.win.json")), "Local win-channel feed index is missing.");

    var manager = new UpdateManager(feedDir, new UpdateOptions { ExplicitChannel = "win" }, locator);
    Require(manager.IsInstalled, "UpdateManager did not recognize a real installed application.");
    var update = await manager.CheckForUpdatesAsync().WaitAsync(cancellation.Token);
    var asset = update?.TargetFullRelease ?? throw new InvalidOperationException("Feed returned no available full update.");
    evidence["targetSemVer"] = asset.Version.ToString();
    Require(string.Equals(asset.Version.ToString(), args[4], StringComparison.Ordinal), "Feed target full SemVer does not match expected target.");
    Require(string.Equals(asset.PackageId, locator.AppId, StringComparison.Ordinal), "Feed package identity differs from the installed application.");
    Require(Path.GetFileName(asset.FileName) == asset.FileName && asset.FileName.IndexOfAny(['/', '\\']) < 0,
        "Feed package name must be a local basename.");
    Require(asset.Size > 0 && asset.SHA256 is { Length: 64 } && asset.SHA256.All(Uri.IsHexDigit),
        "Feed must provide a positive package size and full SHA256.");
    Require(File.Exists(Path.Combine(feedDir, asset.FileName)), "Advertised package is absent from the local feed.");
    evidence["packageFileName"] = asset.FileName;
    evidence["expectedBytes"] = asset.Size;
    evidence["expectedSha256"] = asset.SHA256;
    await manager.DownloadUpdatesAsync(update!, null, cancellation.Token);
    var downloaded = Path.Combine(packagesDir, asset.FileName);
    Require(EqualPath(Path.GetDirectoryName(downloaded)!, packagesDir), "Downloaded package escaped the real package directory.");
    await using var file = File.OpenRead(downloaded);
    var hash = Convert.ToHexString(await SHA256.HashDataAsync(file, cancellation.Token));
    evidence["downloadedPackage"] = downloaded;
    evidence["actualBytes"] = file.Length;
    evidence["actualSha256"] = hash;
    Require(file.Length == asset.Size, "Independent downloaded package size verification failed.");
    Require(string.Equals(hash, asset.SHA256, StringComparison.OrdinalIgnoreCase), "Independent downloaded package SHA256 verification failed.");
    cancellation.Token.ThrowIfCancellationRequested();
    evidence["status"] = "Success";
    Console.WriteLine($"REAL-UPGRADE-DOWNLOAD PASS current={locator.CurrentlyInstalledVersion}; target={asset.Version}; bytes={file.Length}; sha256={hash}");
    Console.WriteLine($"DOWNLOADED-PACKAGE {downloaded}");
    return 0;
}
catch (Exception ex)
{
    evidence["status"] = ex is OperationCanceledException ? "Cancelled" : "Failed";
    evidence["errorType"] = ex.GetType().Name;
    evidence["error"] = ex.Message;
    Console.Error.WriteLine($"REAL-UPGRADE-DOWNLOAD {evidence["status"]} type={ex.GetType().Name}; message={ex.Message}");
    return ex is OperationCanceledException ? 130 : 1;
}
finally
{
    Console.CancelKeyPress -= cancel;
    evidence["finishedUtc"] = DateTimeOffset.UtcNow;
    if (evidenceDir is not null)
    {
        // CreateNew keeps both success and failure evidence from previous runs intact.
        using var output = new FileStream(Path.Combine(evidenceDir, "result.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, evidence, new JsonSerializerOptions { WriteIndented = true });
    }
}
