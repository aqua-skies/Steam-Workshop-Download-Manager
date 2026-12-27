using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Swdm2.Downloads.Segments;

if (args.FirstOrDefault() == "worker")
{
    using var http = new HttpClient(new SocketsHttpHandler { UseProxy = false });
    var downloader = new HttpSegmentDownloader(http, new JsonResumeStore(), maxParallel: 8);
    var result = await downloader.DownloadAsync(new HttpDownloadRequest(args[1], args[2], ExpectedSha256: args[3]));
    Console.WriteLine($"workerPid={Environment.ProcessId}; isOk={result.IsOk}; bytes={result.Value}; error={result.Error}");
    return result.IsOk ? 0 : 1;
}

// Every run owns a fresh directory under this independent verifier's output.
var root = Path.Combine(AppContext.BaseDirectory, "evidence", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var destination = Path.Combine(root, "payload.bin");
var payload = new byte[8 * 1024 * 1024];
for (var i = 0; i < payload.Length; i++) payload[i] = (byte)((i * 31L + i / 251 + 17) % 251);
var expected = Convert.ToHexString(SHA256.HashData(payload));
var ranges = new ConcurrentQueue<RangeEvidence>();
var phase = 1;
var children = new List<Process>();
var builder = WebApplication.CreateBuilder();
builder.Logging.ClearProviders();
builder.WebHost.UseUrls("http://127.0.0.1:0");
await using var app = builder.Build();
app.MapGet("/payload", async context =>
{
    var currentPhase = Volatile.Read(ref phase);
    var raw = context.Request.Headers.Range.ToString();
    var parts = raw.StartsWith("bytes=", StringComparison.Ordinal) ? raw[6..].Split('-') : [];
    if (parts.Length != 2 || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var start)
        || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var end)
        || start < 0 || end < start || end >= payload.Length)
    {
        context.Response.StatusCode = 416;
        return;
    }
    ranges.Enqueue(new(currentPhase, start, end, DateTimeOffset.UtcNow));
    context.Response.StatusCode = 206;
    context.Response.Headers.AcceptRanges = "bytes";
    context.Response.Headers.ETag = "\"dl1-process-kill-stable-v1\"";
    context.Response.Headers.ContentRange = $"bytes {start}-{end}/{payload.Length}";
    context.Response.ContentLength = end - start + 1;
    try
    {
        for (var position = start; position <= end;)
        {
            var count = (int)Math.Min(16 * 1024, end - position + 1);
            await context.Response.Body.WriteAsync(payload.AsMemory((int)position, count), context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted);
            position += count;
            // First segment completes promptly; other workers remain in flight for the hard kill.
            if (end > 0) await Task.Delay(start == 0 ? 2 : 40, context.RequestAborted);
        }
    }
    catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { }
    catch (IOException) { } // Expected when the parent terminates the first worker process.
});

void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
void Record(string message)
{
    var line = $"{DateTimeOffset.UtcNow:O} {message}";
    Console.WriteLine(line);
    File.AppendAllText(Path.Combine(root, "diagnostic.log"), line + Environment.NewLine);
}
Process StartWorker(string url, string name)
{
    var info = new ProcessStartInfo("dotnet")
    {
        UseShellExecute = false, CreateNoWindow = true,
        RedirectStandardOutput = true, RedirectStandardError = true,
        WorkingDirectory = root
    };
    foreach (var value in new[] { typeof(Program).Assembly.Location, "worker", url, destination, expected })
        info.ArgumentList.Add(value);
    var process = Process.Start(info) ?? throw new InvalidOperationException("Worker did not start.");
    children.Add(process);
    process.OutputDataReceived += (_, e) => { if (e.Data is not null) File.AppendAllText(Path.Combine(root, name + ".stdout.log"), e.Data + Environment.NewLine); };
    process.ErrorDataReceived += (_, e) => { if (e.Data is not null) File.AppendAllText(Path.Combine(root, name + ".stderr.log"), e.Data + Environment.NewLine); };
    process.BeginOutputReadLine();
    process.BeginErrorReadLine();
    Record($"started name={name}; pid={process.Id}");
    return process;
}

try
{
    await app.StartAsync();
    var url = app.Urls.Single() + "/payload";
    Record($"root={root}; sourceBytes={payload.Length}; expectedSha256={expected}; source={url}");
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
    var first = StartWorker(url, "first");
    var store = new JsonResumeStore();
    ResumeMetadata? observed;
    do
    {
        Require(!first.HasExited, "First worker exited before the partial-persistence kill window.");
        await Task.Delay(20, deadline.Token);
        observed = store.Load(destination);
    } while (observed is null || !observed.Segments.Any(s => s.Done) || !observed.Segments.Any(s => !s.Done));
    File.WriteAllText(Path.Combine(root, "before-kill-metadata.json"), JsonSerializer.Serialize(observed));
    Record($"kill requested pid={first.Id}; done={observed.Segments.Count(s => s.Done)}; pending={observed.Segments.Count(s => !s.Done)}");
    first.Kill(entireProcessTree: true);
    await first.WaitForExitAsync(deadline.Token);
    first.WaitForExit();
    Record($"kill confirmed pid={first.Id}; hasExited={first.HasExited}; exitCode={first.ExitCode}");
    var killed = store.Load(destination);
    Require(killed is not null && killed.Segments.Any(s => s.Done) && killed.Segments.Any(s => !s.Done), "Kill did not preserve a partial resume table.");
    File.Copy(destination + ".download", Path.Combine(root, "after-kill.download"));
    // After process exit no managed writer or graceful disposal can flush on its behalf.
    using (var file = File.OpenRead(destination))
    {
        foreach (var done in killed!.Segments.Where(s => s.Done))
        {
            file.Position = done.Start;
            var bytes = new byte[checked((int)done.Length)];
            await file.ReadExactlyAsync(bytes, deadline.Token);
            Require(bytes.AsSpan().SequenceEqual(payload.AsSpan((int)done.Start, bytes.Length)), "Persisted Done segment lost bytes after hard kill.");
        }
    }
    Volatile.Write(ref phase, 2);
    var second = StartWorker(url, "resume");
    Require(second.Id != first.Id, "Resume must run in a different process.");
    await second.WaitForExitAsync(deadline.Token);
    second.WaitForExit();
    Require(second.ExitCode == 0, $"Resume worker failed with exitCode={second.ExitCode}.");
    var resumeRanges = ranges.Where(r => r.Phase == 2 && r.End > 0).ToArray();
    Require(resumeRanges.Length > 0, "No actual resume ranges were served.");
    foreach (var done in killed!.Segments.Where(s => s.Done))
        foreach (var range in resumeRanges)
        {
            var overlap = Math.Max(0, Math.Min(done.End, range.End + 1) - Math.Max(done.Start, range.Start));
            Require(overlap <= HttpSegmentDownloader.OverlapBytes, "A completed segment was downloaded again beyond the allowed join overlap.");
        }
    foreach (var pending in killed.Segments.Where(s => !s.Done))
        Require(resumeRanges.Any(r => r.Start <= pending.Start && r.End + 1 >= pending.End), "An unfinished segment was not resumed.");
    using var final = File.OpenRead(destination);
    var actual = Convert.ToHexString(await SHA256.HashDataAsync(final, deadline.Token));
    Require(final.Length == payload.Length && actual == expected, "Parent independent final size/hash mismatch.");
    Require(!File.Exists(destination + ".download"), "Successful delivery retained resume metadata.");
    Record($"PASS firstPid={first.Id}; resumePid={second.Id}; bytes={final.Length}; sha256={actual}; doneSegments={killed.Segments.Count(s => s.Done)}; resumeRanges={resumeRanges.Length}; completedSegmentRedownload=false; resumeMetadataRemoved=true");
    return 0;
}
catch (Exception ex)
{
    Record($"FAIL type={ex.GetType().Name}; message={ex.Message}");
    return 1;
}
finally
{
    foreach (var child in children)
    {
        if (!child.HasExited) { child.Kill(entireProcessTree: true); await child.WaitForExitAsync(); }
        child.Dispose();
    }
    await app.StopAsync();
    File.WriteAllText(Path.Combine(root, "ranges.json"), JsonSerializer.Serialize(ranges.ToArray(), new JsonSerializerOptions { WriteIndented = true }));
}

internal sealed record RangeEvidence(int Phase, long Start, long End, DateTimeOffset Utc);
