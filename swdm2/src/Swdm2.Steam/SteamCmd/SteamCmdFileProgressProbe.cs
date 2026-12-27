using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Swdm2.Steam.SteamCmd;

// Observe only the requested item's content and native download directories. Existing
// preallocated files establish the baseline; their size does not prove new progress or success.
internal sealed class SteamCmdFileProgressProbe
{
    private readonly string[] _directories;
    private Dictionary<string, FileStamp> _previous;

    public SteamCmdFileProgressProbe(params string[] directories)
    {
        _directories = directories.ToArray();
        _previous = Capture();
    }

    public (long Bytes, bool HasActivity) Sample()
    {
        var current = Capture();
        var changed = current.Any(file => !_previous.TryGetValue(file.Key, out var previous)
            || previous.Length != file.Value.Length || previous.LastWriteTimeUtc != file.Value.LastWriteTimeUtc
            || (previous.Fingerprint is not null && file.Value.Fingerprint is not null
                && previous.Fingerprint != file.Value.Fingerprint));
        _previous = current;
        return (current.Values.Sum(file => file.Length), changed);
    }

    private Dictionary<string, FileStamp> Capture()
    {
        var readBudget = 256 * 1024;
        var files = new Dictionary<string, FileStamp>(OperatingSystem.IsWindows()
            ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
        };
        foreach (var directory in _directories)
        {
            try
            {
                if (!Directory.Exists(directory)) continue;
                foreach (var path in Directory.EnumerateFiles(directory, "*", options).Order(StringComparer.Ordinal))
                {
                    try
                    {
                        var info = new FileInfo(path);
                        files[path] = new FileStamp(info.Length, info.LastWriteTimeUtc, Fingerprint(path, info.Length, ref readBudget));
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return files;
    }

    // Fixed offsets are essential: moving the sample would manufacture activity on an unchanged file.
    // At most 64 KiB/file and 256 KiB/sample, including the initial baseline. This is liveness only.
    private static string? Fingerprint(string path, long length, ref int budget)
    {
        const int block = 16 * 1024;
        var allowance = (int)Math.Min(Math.Min(length, 4L * block), budget);
        if (allowance == 0) return null;
        budget -= allowance;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[block];
        var blocks = (allowance + block - 1) / block;
        for (var i = 0; i < blocks; i++)
        {
            var count = Math.Min(block, allowance - i * block);
            stream.Position = length <= allowance ? i * block : (length - count) * i / Math.Max(1, blocks - 1);
            var read = stream.ReadAtLeast(buffer.AsSpan(0, count), count, throwOnEndOfStream: false);
            hash.AppendData(buffer.AsSpan(0, read));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private readonly record struct FileStamp(long Length, DateTime LastWriteTimeUtc, string? Fingerprint);
}

// Native rate lines supply liveness while Windows keeps a preallocated file's mtime unchanged.
// Never replay old log bytes, and never translate these signals into transferred-byte reports.
internal sealed class SteamCmdNativeProgressProbe
{
    private const int ReadLimit = 64 * 1024;
    private const int LineLimit = 4096;
    private readonly string _path;
    private readonly int _app;
    private readonly ulong _item;
    private long _offset;
    private readonly StringBuilder _line = new();
    private bool _discardLine, _downloading, _otherItem;
    private long _highestBytes;
    private readonly SteamCmdNativeRequestProbe _request;

    public SteamCmdNativeProgressProbe(string path, int app, ulong item)
    {
        _path = path; _app = app; _item = item;
        _request = new SteamCmdNativeRequestProbe(Path.Combine(Path.GetDirectoryName(path)!, "workshop_log.txt"), app, item);
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            _offset = stream.Length;
            if (_offset > 0) { stream.Position = _offset - 1; _discardLine = stream.ReadByte() != '\n'; }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // Per-sample fixed categories; never retain or emit the original native line.
    internal int NewLines { get; private set; }
    internal string Recognition { get; private set; } = "none";

    public bool Sample(bool requestedItemDownloading, CancellationToken ct = default)
    {
        NewLines = 0;
        Recognition = "none";
        if (ct.IsCancellationRequested) { Recognition = "cancelled"; return false; }
        _request.Sample();
        var activity = false;
        try
        {
            using var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length < _offset)
            { _offset = stream.Length; _line.Clear(); _discardLine = true; _downloading = false; _request.Revoke(); return false; }
            stream.Position = _offset;
            var buffer = new byte[ReadLimit];
            var read = stream.Read(buffer);
            _offset += read;
            for (var i = 0; i < read; i++)
            {
                var c = (char)buffer[i];
                if (c == '\n')
                {
                    if (!_discardLine) { NewLines++; activity |= Observe(_line.ToString(), requestedItemDownloading); }
                    _line.Clear(); _discardLine = false;
                }
                else if (!_discardLine && c != '\r')
                {
                    if (_line.Length == LineLimit) { _line.Clear(); _discardLine = true; }
                    else _line.Append(c);
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return activity;
    }

    private bool Observe(string line, bool requestedItemDownloading)
    {
        var item = Regex.Match(line, @"Validating active workshop item (\d+)", RegexOptions.CultureInvariant);
        if (item.Success) _otherItem = item.Groups[1].Value != _item.ToString(CultureInfo.InvariantCulture);
        var app = Regex.Match(line, @"AppID (\d+) ", RegexOptions.CultureInvariant);
        if (app.Success)
        {
            if (app.Groups[1].Value != _app.ToString(CultureInfo.InvariantCulture)) { _downloading = false; return false; }
            if (line.Contains("Workshop update changed", StringComparison.Ordinal))
                _downloading = line.Contains("Downloading", StringComparison.Ordinal);
        }
        if (!requestedItemDownloading && !_request.IsRequestedItem) { Recognition = "item-context-missing"; return false; }
        if (_otherItem || _request.IsOtherItem) { Recognition = "other-item"; return false; }
        if (!_downloading) { Recognition = "download-context-missing"; return false; }
        var bytes = Regex.Match(line, @"\bdownload (\d+)/(\d+)", RegexOptions.CultureInvariant);
        if (bytes.Success && long.TryParse(bytes.Groups[1].Value, out var count) && count > _highestBytes)
        { _highestBytes = count; Recognition = "bytes-increased"; return true; }
        var rate = Regex.Match(line, @"^(?:\[[^\]\r\n]{1,40}\] )?Current download rate: ([0-9.]+) Mbps$", RegexOptions.CultureInvariant);
        var positive = rate.Success && double.TryParse(rate.Groups[1].Value, NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var value) && value > 0;
        if (rate.Success) Recognition = positive ? "positive-rate" : "zero-rate";
        return positive;
    }
}

// Independent append-only identity channel. Identity itself never counts as transfer activity.
// A matching app alone is insufficient: only a complete new exact item request/start authorizes rates.
internal sealed class SteamCmdNativeRequestProbe
{
    private readonly string _path;
    private readonly int _app;
    private readonly ulong _item;
    private long _offset;
    private readonly StringBuilder _line = new();
    private bool _discardLine;
    internal bool IsRequestedItem { get; private set; }
    internal bool IsOtherItem { get; private set; }

    internal SteamCmdNativeRequestProbe(string path, int app, ulong item)
    {
        _path = path; _app = app; _item = item;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            _offset = stream.Length;
            if (_offset > 0) { stream.Position = _offset - 1; _discardLine = stream.ReadByte() != '\n'; }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal void Revoke() { IsRequestedItem = false; IsOtherItem = true; }

    internal void Sample()
    {
        try
        {
            using var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length < _offset)
            {
                _offset = stream.Length; _line.Clear(); _discardLine = true; Revoke(); return;
            }
            stream.Position = _offset;
            var buffer = new byte[64 * 1024];
            var read = stream.Read(buffer); _offset += read;
            for (var i = 0; i < read; i++)
            {
                var c = (char)buffer[i];
                if (c == '\n')
                {
                    if (!_discardLine) Observe(_line.ToString());
                    _line.Clear(); _discardLine = false;
                }
                else if (!_discardLine && c != '\r')
                {
                    if (_line.Length >= 4096) { _line.Clear(); _discardLine = true; Revoke(); }
                    else _line.Append(c);
                }
            }
        }
        catch (IOException) { if (_offset > 0 || IsRequestedItem) Revoke(); }
        catch (UnauthorizedAccessException) { if (_offset > 0 || IsRequestedItem) Revoke(); }
    }

    private void Observe(string line)
    {
        var match = Regex.Match(line,
            @"^(?:\[[^\]\r\n]{1,40}\] )?\[AppID (\d+)\] (?:Download item (\d+) requested by app|Starting Workshop download job \(requested item (\d+) \))$",
            RegexOptions.CultureInvariant);
        if (!match.Success) return;
        var item = match.Groups[2].Success ? match.Groups[2].Value : match.Groups[3].Value;
        IsRequestedItem = match.Groups[1].Value == _app.ToString(CultureInfo.InvariantCulture)
            && item == _item.ToString(CultureInfo.InvariantCulture);
        IsOtherItem = !IsRequestedItem;
    }
}
