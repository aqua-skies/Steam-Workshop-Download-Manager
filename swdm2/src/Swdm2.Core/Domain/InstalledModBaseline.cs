using System.Text.Json;

namespace Swdm2.Core.Domain;

/// <summary>Remote observation associated with a successful publication. It is not a local SHA.
/// VerifiedInstalledVersion is true only when the installed content version was independently established.</summary>
public sealed record InstalledModBaseline(int Version, int AppId, ulong ItemId, string Title,
    DateTime? RemoteUpdatedUtc, ulong? RemoteSize, ulong? ContentHandle, DateTimeOffset PublishedAt,
    bool VerifiedInstalledVersion = false)
{
    public const string FileName = ".swdm-installed.json";

    public static InstalledModBaseline? Read(string directory, AppId appId, PublishedFileId itemId)
    {
        var path = Path.Combine(directory, FileName);
        if (!File.Exists(path)) return null;
        try
        {
            var value = JsonSerializer.Deserialize<InstalledModBaseline>(File.ReadAllText(path));
            return value is { Version: 1 } && value.AppId == appId.Value && value.ItemId == itemId.Value
                && value.PublishedAt != default && value.PublishedAt <= DateTimeOffset.UtcNow.AddMinutes(5) ? value : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    public static void WriteObservation(string directory, WorkshopItem item)
    {
        // Metadata fetched before download cannot prove which version SteamCMD ultimately installed.
        var value = new InstalledModBaseline(1, item.AppId.Value, item.Id.Value, item.Title,
            item.LastUpdatedUtc, item.FileSize, item.ContentHandle, DateTimeOffset.UtcNow);
        Write(directory, value);
    }

    public static void Write(string directory, InstalledModBaseline value)
    {
        var target = Path.Combine(directory, FileName);
        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(value));
            File.Move(temporary, target, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
