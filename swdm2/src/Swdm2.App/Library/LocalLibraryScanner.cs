using System.IO;
using Swdm2.Core.Domain;
using Swdm2.Core.Paths;

namespace Swdm2.App.Library;

/// <summary>
/// 本地库默认扫描器（t51 D5.12 期间的轻量实现；D6.1 阶段 6 替换为真实库管理）。
/// 扫描逻辑=WorkshopContent 根下按游戏目录（数字名=AppId)→item 目录（数字名=PublishedFileId)。
/// 目录不存在/无条目=空列表（诚实降级，不抛）。
/// </summary>
public sealed class LocalLibraryScanner : ILibraryScanner
{
    private readonly IPathService _paths;
    private readonly string[] _knownAppIds;

    /// <param name="knownAppIds">已知游戏 AppId 列表（用户绑定过的游戏；空=扫根目录全部数字子目录）。</param>
    public LocalLibraryScanner(IPathService paths, IEnumerable<int>? knownAppIds = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
        _knownAppIds = (knownAppIds ?? Array.Empty<int>()).Select(v => v.ToString()).ToArray();
    }

    public Task<IReadOnlyList<ModLibraryEntry>> ScanAsync(CancellationToken ct = default)
        => Task.Run(() => Scan(ct), ct);

    private IReadOnlyList<ModLibraryEntry> Scan(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var entries = new List<ModLibraryEntry>();
        // The content root has no game identity. Never manufacture an invalid AppId
        // merely to ask the path service for its parent directory.
        var contentRoot = Path.Combine(_paths.SteamCmdDirectory, "steamapps", "workshop", "content");
        if (!Directory.Exists(contentRoot))
            return entries;

        foreach (var gameDir in Directory.EnumerateDirectories(contentRoot))
        {
            ct.ThrowIfCancellationRequested();
            var gameName = Path.GetFileName(gameDir);
            if (!int.TryParse(gameName, out var appId) || appId <= 0)
                continue;
            if (_knownAppIds.Length > 0 && !_knownAppIds.Contains(gameName))
                continue;

            foreach (var itemDir in Directory.EnumerateDirectories(gameDir))
            {
                ct.ThrowIfCancellationRequested();
                var itemIdRaw = Path.GetFileName(itemDir);
                if (!ulong.TryParse(itemIdRaw, out var itemId) || itemId == 0)
                    continue;

                var info = new DirectoryInfo(itemDir);
                var baseline = InstalledModBaseline.Read(itemDir, new AppId(appId), new PublishedFileId(itemId));
                entries.Add(new ModLibraryEntry(new(itemId), new(appId),
                    title: baseline?.Title ?? itemIdRaw,
                    relativePath: Path.Combine(gameName, itemIdRaw))
                {
                    InstalledAtUtc = info.CreationTimeUtc,
                    FileSize = SafeDirectorySize(itemDir, ct),
                    Baseline = baseline,
                    ItemLastUpdatedUtc = baseline?.VerifiedInstalledVersion == true ? baseline.RemoteUpdatedUtc : null,
                    ScanFingerprint = ScanFingerprint(itemDir, ct),
                });
            }
        }

        return entries;
    }

    private static string ScanFingerprint(string directory, CancellationToken ct)
    {
        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        foreach (var path in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            var info = new FileInfo(path);
            hash.AppendData(System.Text.Encoding.UTF8.GetBytes($"{Path.GetRelativePath(directory, path)}\0{info.Length}\0{info.LastWriteTimeUtc.Ticks}\n"));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static ulong? SafeDirectorySize(string dir, CancellationToken ct)
    {
        try
        {
            ulong sum = 0;
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                ct.ThrowIfCancellationRequested();
                if (Path.GetFileName(f) != InstalledModBaseline.FileName) sum += (ulong)new FileInfo(f).Length;
            }
            return sum;
        }
        catch (UnauthorizedAccessException)
        {
            return null; // 权限不足=未知（诚实 null，不造假）
        }
    }
}
