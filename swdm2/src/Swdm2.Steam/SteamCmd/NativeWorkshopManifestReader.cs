using System.Globalization;
using SteamKit2;
using Swdm2.Core.Domain;

namespace Swdm2.Steam.SteamCmd;

/// <summary>Reads only the exact native installed item subtree after SteamCMD success.
/// hcontent_file is the workshop manifest ID (SteamRE DepotDownloader ProcessPublishedFileAsync).
/// Native ACF manifest/size/time correspondence is additionally recorded in the Nov19 public-field comparison evidence.</summary>
public static class NativeWorkshopManifestReader
{
    public static InstalledModBaseline? Read(string installRoot, string stagedItemDirectory, WorkshopItem requested)
    {
        var path = Path.Combine(installRoot, "steamapps", "workshop", $"appworkshop_{requested.AppId.Value}.acf");
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 1024 * 1024) return null;
            ulong size = 0;
            var pending = new Stack<string>();
            pending.Push(stagedItemDirectory);
            while (pending.TryPop(out var directory))
            {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) return null;
                foreach (var file in Directory.EnumerateFileSystemEntries(directory))
                {
                    var attributes = File.GetAttributes(file);
                    if ((attributes & FileAttributes.ReparsePoint) != 0) return null;
                    if ((attributes & FileAttributes.Directory) != 0) pending.Push(file);
                    else if (Path.GetFileName(file) != InstalledModBaseline.FileName)
                        checked { size += (ulong)new FileInfo(file).Length; }
                }
            }
            return Parse(File.ReadAllText(path), requested.AppId, requested.Id, requested.Title, size);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OverflowException or ArgumentException)
        { return null; }
    }

    public static InstalledModBaseline? Parse(string text, AppId appId, PublishedFileId itemId, string title, ulong actualSize)
    {
        if (text.Length > 1024 * 1024) return null;
        var root = KeyValue.LoadFromString(text);
        if (root is null || root.Name != "AppWorkshop" || Scalar(root, "appid") != appId.Value.ToString(CultureInfo.InvariantCulture)
            || Scalar(root, "NeedsUpdate") != "0" || Scalar(root, "NeedsDownload") != "0") return null;
        var installed = Child(Child(root, "WorkshopItemsInstalled"), itemId.Value.ToString(CultureInfo.InvariantCulture));
        var details = Child(Child(root, "WorkshopItemDetails"), itemId.Value.ToString(CultureInfo.InvariantCulture));
        if (!ulong.TryParse(Scalar(installed, "manifest"), NumberStyles.None, CultureInfo.InvariantCulture, out var manifest) || manifest == 0
            || !ulong.TryParse(Scalar(installed, "size"), NumberStyles.None, CultureInfo.InvariantCulture, out var size) || size == 0 || size != actualSize
            || !long.TryParse(Scalar(installed, "timeupdated"), NumberStyles.None, CultureInfo.InvariantCulture, out var time) || time <= 0
            || Scalar(details, "manifest") != manifest.ToString(CultureInfo.InvariantCulture)
            || Scalar(details, "latest_manifest") != manifest.ToString(CultureInfo.InvariantCulture)
            || Scalar(details, "timeupdated") != time.ToString(CultureInfo.InvariantCulture)
            || Scalar(details, "latest_timeupdated") != time.ToString(CultureInfo.InvariantCulture)) return null;
        DateTime updated;
        try { updated = DateTimeOffset.FromUnixTimeSeconds(time).UtcDateTime; }
        catch (ArgumentOutOfRangeException) { return null; }
        if (updated > DateTime.UtcNow.AddMinutes(5)) return null;
        return new InstalledModBaseline(1, appId.Value, itemId.Value, title, updated, size, manifest,
            DateTimeOffset.UtcNow, VerifiedInstalledVersion: true);
    }

    private static KeyValue? Child(KeyValue? parent, string name)
    {
        if (parent is null) return null;
        var found = parent.Children.Where(child => child.Name == name).Take(2).ToArray();
        return found.Length == 1 ? found[0] : null;
    }
    private static string? Scalar(KeyValue? parent, string name)
    {
        var child = Child(parent, name);
        return child?.Children.Count == 0 ? child.Value : null;
    }
}
