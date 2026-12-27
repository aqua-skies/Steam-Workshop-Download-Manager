using System.Security.Cryptography;
using Swdm2.Steam.Cdn;

namespace Swdm2.Downloads.Providers;

/// <summary>Assembles a complete manifest in an owned, unpublished directory.</summary>
internal sealed class CdnContentAssembly : IDisposable
{
    private sealed record FileState(ManifestFile Manifest, string Path, HashSet<string> Pending);
    private readonly Dictionary<string, FileState> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _root;
    public string ItemDirectory { get; }

    public CdnContentAssembly(string destination, ManifestHandle manifest)
    {
        var canonicalDestination = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));
        var parent = Path.GetDirectoryName(canonicalDestination) ?? throw new InvalidDataException("Missing destination parent.");
        _root = Path.Combine(parent, ".swdm-staging", Guid.NewGuid().ToString("N"));
        ItemDirectory = Path.Combine(_root, "item");
        for (DirectoryInfo? ancestor = new DirectoryInfo(ItemDirectory); ancestor is not null; ancestor = ancestor.Parent)
            if (ancestor.Exists && (ancestor.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Staging cannot traverse a symbolic link or junction.");
        ulong total = 0;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in manifest.Files)
        {
            var name = Normalize(file.IsDirectory ? file.FileName.TrimEnd('/', '\\') : file.FileName);
            if (!names.Add(name)) throw new InvalidDataException("Duplicate manifest path.");
            if (file.IsDirectory)
            {
                if (file.TotalSize != 0 || file.Chunks.Count != 0) throw new InvalidDataException("Directory entry has payload.");
                directories.Add(name);
                continue;
            }
            if (file.TotalSize > long.MaxValue || !_files.TryAdd(name, new(file, Path.Combine(ItemDirectory, name), new())))
                throw new InvalidDataException("Duplicate or oversized manifest file.");
            total = checked(total + file.TotalSize);
            ulong end = 0;
            foreach (var chunk in file.Chunks.OrderBy(c => c.Offset))
            {
                if (chunk.UncompressedLength == 0 || chunk.Offset != end || chunk.Offset > file.TotalSize || chunk.UncompressedLength > file.TotalSize - chunk.Offset)
                    throw new InvalidDataException("Manifest chunks overlap, have gaps, or exceed file bounds.");
                end = checked(end + chunk.UncompressedLength);
                if (!_files[name].Pending.Add(Key(chunk.ChunkIdHex, chunk.Offset, chunk.UncompressedLength)))
                    throw new InvalidDataException("Duplicate manifest chunk.");
            }
            if (end != file.TotalSize || file.FileHashHex.Length != 40 || !file.FileHashHex.All(Uri.IsHexDigit))
                throw new InvalidDataException("Incomplete manifest or invalid file hash.");
        }
        if (total == 0 || total != manifest.TotalUncompressedSize) throw new InvalidDataException("Manifest has no payload or inconsistent total size.");
        foreach (var name in names)
            for (var ancestor = Path.GetDirectoryName(name); !string.IsNullOrEmpty(ancestor); ancestor = Path.GetDirectoryName(ancestor))
                if (_files.ContainsKey(ancestor)) throw new InvalidDataException("Manifest file/directory collision.");
        try
        {
            foreach (var directory in directories) Directory.CreateDirectory(Path.Combine(ItemDirectory, directory));
            foreach (var state in _files.Values)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(state.Path)!);
                using var stream = new FileStream(state.Path, FileMode.CreateNew, FileAccess.Write);
                stream.SetLength((long)state.Manifest.TotalSize);
            }
        }
        catch { Dispose(); throw; }
    }

    private static string Normalize(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || Path.IsPathRooted(name) || name.Contains(':')) throw new InvalidDataException("Unsafe manifest filename.");
        var parts = name.Replace('\\', '/').Split('/');
        if (parts.Any(p => p.Length == 0 || p is "." or ".." || p.EndsWith('.') || p.EndsWith(' ') || p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            || parts.Any(p => IsDeviceName(p))
            || parts.Any(p => p.Equals(Swdm2.Core.Domain.InstalledModBaseline.FileName, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Unsafe manifest filename.");
        return Path.Combine(parts);
    }
    private static bool IsDeviceName(string part)
    {
        var stem = part.Split('.')[0].ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL"
            || (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && stem[3] is >= '1' and <= '9');
    }
    private static string Key(string id, ulong offset, uint length) => $"{id.ToUpperInvariant()}:{offset}:{length}";
    public async Task WriteAsync(ChunkResult chunk, CancellationToken ct)
    {
        var name = Normalize(chunk.FileName);
        if (!_files.TryGetValue(name, out var state) || chunk.Data.LongLength != chunk.UncompressedLength
            || !state.Pending.Remove(Key(chunk.ChunkIdHex, chunk.Offset, chunk.UncompressedLength)))
            throw new InvalidDataException("Unexpected, duplicate, or malformed downloaded chunk.");
        await using var stream = new FileStream(state.Path, FileMode.Open, FileAccess.Write, FileShare.None, 65536, true);
        stream.Position = checked((long)chunk.Offset);
        await stream.WriteAsync(chunk.Data, ct).ConfigureAwait(false);
    }
    public async Task VerifyAsync(CancellationToken ct)
    {
        foreach (var state in _files.Values)
        {
            if (state.Pending.Count != 0) throw new InvalidDataException("Downloaded manifest is incomplete.");
            await using var stream = File.OpenRead(state.Path);
            var hash = Convert.ToHexString(await SHA1.HashDataAsync(stream, ct).ConfigureAwait(false));
            if ((ulong)stream.Length != state.Manifest.TotalSize || !hash.Equals(state.Manifest.FileHashHex, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Downloaded file hash mismatch.");
        }
    }
    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
