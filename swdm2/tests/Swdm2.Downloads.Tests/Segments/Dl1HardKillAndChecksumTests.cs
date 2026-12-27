using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Swdm2.Core.Results;
using Swdm2.Downloads.Disk;
using Swdm2.Downloads.Segments;
using Xunit;

namespace Swdm2.Downloads.Tests.Segments;

/// <summary>
/// DL-1（P0）验收：硬 kill 续传漂移修复 + final checksum。
/// - 硬 kill 确定性模拟：BufferedKillWriter 复刻「缓冲未落盘但 Done 已标」时序（未 Flush 的写只存在内存，
///   DisposeAsync 丢弃未 flush 缓冲=进程被杀时 FileStream 托管缓冲丢失）；ct 软取消触发正常取消路径
///   （PersistAsync 已写 Done 元数据），二者叠加=完整硬 kill 语义。
/// - 判据：续传后文件字节完整无零填充空洞（Done 段字节在 kill 后确已落盘）；
///   final checksum=size+段范围核算+可选 SHA256，失败 purge 重试≤3。
/// - PCL2 范本（dlk_pcl2_ref §1.3）：整文件校验+失败重试≤3+删文件重下；避开反面教材（不清缓存目录）。
/// </summary>
[Trait("Category", "Downloads")]
public sealed class Dl1HardKillAndChecksumTests : IDisposable
{
    private const int BigSize = 512 * 1024;
    private const long MinSeg = 128 * 1024; // 512KB→4 段（kill 窗内确定有 Done 段+在途段）
    private readonly byte[] _big = new byte[BigSize];
    private readonly WebApplication _app;
    private readonly string _baseAddress;

    public Dl1HardKillAndChecksumTests()
    {
        // 确定性内容（非随机：可逐字节比对）
        for (var i = 0; i < _big.Length; i++) _big[i] = (byte)(i % 251);

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0"); // 随机端口=禁公网/无冲突
        _app = builder.Build();

        _app.MapGet("/big", () => Results.File(_big, "application/octet-stream", "big.bin",
            enableRangeProcessing: true));

        // 段起点越高延迟越大（段0≈240ms 完成 / 段3≈3.1s）：取消时必含「Done 段 + 在途段」
        _app.MapGet("/slow", async ctx =>
        {
            ctx.Response.Headers.ETag = "\"stable-slow-fixture\"";
            var rangeHeader = ctx.Request.Headers.Range.ToString();
            if (!HttpSegmentKestrelTests.TryParseRange(rangeHeader, _big.Length, out var start, out var end))
            {
                ctx.Response.StatusCode = 200;
                await ctx.Response.Body.WriteAsync(_big);
                return;
            }
            ctx.Response.StatusCode = 206;
            ctx.Response.Headers.AcceptRanges = "bytes";
            ctx.Response.Headers.ContentRange = $"bytes {start}-{end}/{_big.Length}";
            ctx.Response.ContentLength = end - start + 1;
            ctx.Response.ContentType = "application/octet-stream";
            var chunk = new byte[16 * 1024];
            var pos = start;
            while (pos <= end)
            {
                var take = (int)Math.Min(chunk.Length, end - pos + 1);
                Array.Copy(_big, pos, chunk, 0, take);
                await ctx.Response.Body.WriteAsync(chunk.AsMemory(0, take));
                await Task.Delay(30 + (int)(start / (16 * 1024)) * 15);
                pos += take;
            }
        });

        _app.Start();
        _baseAddress = _app.Urls.First();
    }

    /// <summary>硬 kill 模拟：Done 已标但字节未落盘的时序 → 续传后完整无零洞。</summary>
    [Fact]
    public async Task HardKill_Buffer_Loss_Then_Resume_No_Zero_Hole()
    {
        var dest = TempPath("kill.bin");
        var store = new JsonResumeStore();
        var downloader = new HttpSegmentDownloader(new HttpClient(), store, maxParallel: 4)
        {
            WriterFactory = (path, length) => new BufferedKillWriter(path, length),
            MinSegmentBytes = MinSeg
        };

        // 1) kill：等至少一段标 Done 并 Persist（kill 窗成立的确定性门，非固定延时）
        using var killCts = new CancellationTokenSource();
        var first = downloader.DownloadAsync(new HttpDownloadRequest($"{_baseAddress}/slow", dest), null, killCts.Token);
        ResumeMetadata? meta = null;
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            meta = store.Load(dest);
            if (meta is { } m && m.Segments.Any(s => s.Done)) break;
            await Task.Delay(50);
        }
        Assert.NotNull(meta);
        Assert.Contains(meta!.Segments, s => s.Done);

        await Task.Delay(300); // 让其余段进入在途（段1 尚未完成=不会被标 Done）
        killCts.Cancel();
        var firstResult = await first;
        Assert.False(firstResult.IsOk);
        Assert.Equal(SteamError.Cancelled, firstResult.Error);
        meta = store.Load(dest);
        Assert.NotNull(meta);
        Assert.Contains(meta!.Segments, s => !s.Done);

        // (a) 顺序不变量的直接断言：kill 后（DisposeAsync 已丢弃未 flush 缓冲），
        //     已标 Done 的段字节已在盘上（无修复时该断言必 failure：字节被丢弃=零填充）
        var bytesOnDisk = await File.ReadAllBytesAsync(dest);
        foreach (var s in meta.Segments.Where(s => s.Done))
            for (var i = 0; i < s.Length; i++)
                Assert.Equal(_big[s.Start + i], bytesOnDisk[s.Start + i]);

        // 2) 续传（真实 writer；同 MinSegmentBytes=段表对齐→Done 段跳过、在途段重下）
        using var resumeHttp = new HttpClient();
        var requestedEnds = new System.Collections.Concurrent.ConcurrentBag<long>();
        var resumeDownloader = new HttpSegmentDownloader(resumeHttp, store, maxParallel: 4)
        {
            MinSegmentBytes = MinSeg,
            SendFunc = async (_, request, token) =>
            {
                if (request.Headers.Range?.Ranges.Single().To is long end && end > 0)
                    requestedEnds.Add(end);
                return await resumeHttp.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            }
        };
        var second = await resumeDownloader.DownloadAsync(new HttpDownloadRequest($"{_baseAddress}/slow", dest));

        Assert.True(second.IsOk, $"续传失败={second.Error}");
        Assert.Equal(BigSize, second.Value);
        Assert.Equal(_big, await File.ReadAllBytesAsync(dest)); // 判据核心：字节完整无零填充空洞
        foreach (var completed in meta.Segments.Where(s => s.Done))
            Assert.DoesNotContain(completed.End - 1, requestedEnds);
        Assert.False(File.Exists(dest + ".download")); // 完成=续存清除
    }

    /// <summary>final checksum 兜底：「全段 Done + 文件中段全零」外部损坏 → 检出→purge→重下→正确交付。</summary>
    [Fact]
    public async Task Corrupt_Zero_Hole_Detected_And_Redownloaded()
    {
        var dest = TempPath("corrupt.bin");
        var store = new JsonResumeStore();

        // 伪造「修复前/外部损坏」状态：全段 Done + [128K,256K) 全零（=SetLength 空洞特征）
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        var content = new byte[BigSize];
        Array.Copy(_big, content, BigSize);
        Array.Clear(content, 128 * 1024, 128 * 1024);
        await File.WriteAllBytesAsync(dest, content);

        var segs = FourSegments().Select(s => s with { Done = true }).ToList();
        await store.SaveAsync(dest, new ResumeMetadata($"{_baseAddress}/big", BigSize, null, null, BigSize, segs, null));

        var downloader = new HttpSegmentDownloader(new HttpClient(), store, maxParallel: 4)
        {
            MinSegmentBytes = MinSeg
        };
        var result = await downloader.DownloadAsync(new HttpDownloadRequest($"{_baseAddress}/big", dest));

        Assert.True(result.IsOk, $"损坏重下失败={result.Error}");
        Assert.Equal(_big, await File.ReadAllBytesAsync(dest)); // 空洞被重下修复
        Assert.False(File.Exists(dest + ".download"));
    }

    /// <summary>SHA256 显式哈希源：正确→通过；错误→重试耗尽→InvalidChecksum+产物删除（PCL2 判据）。</summary>
    [Fact]
    public async Task Final_Checksum_Sha256_Match_And_Mismatch()
    {
        var goodDest = TempPath("sha_ok.bin");
        var goodSha = Convert.ToHexString(SHA256.HashData(_big));
        var downloader = new HttpSegmentDownloader(new HttpClient(), new JsonResumeStore(), maxParallel: 4);

        var ok = await downloader.DownloadAsync(new HttpDownloadRequest($"{_baseAddress}/big", goodDest)
        {
            ExpectedSha256 = goodSha
        });
        Assert.True(ok.IsOk, ok.Error?.ToString() ?? "ok-fail");
        Assert.Equal(_big, await File.ReadAllBytesAsync(goodDest));

        // 错误 SHA：3 次全量重试耗尽 → InvalidChecksum + 产物/续存删除（"校验失败重试≤3次后删文件"）
        var badDest = TempPath("sha_bad.bin");
        var bad = await downloader.DownloadAsync(new HttpDownloadRequest($"{_baseAddress}/big", badDest)
        {
            ExpectedSha256 = new string('0', 64)
        });
        Assert.False(bad.IsOk);
        Assert.Equal(SteamError.InvalidChecksum, bad.Error);
        Assert.False(File.Exists(badDest));
        Assert.False(File.Exists(badDest + ".download"));
    }

    /// <summary>DownloadIntegrity 四检纯单元（ Theory×6: 覆盖通过/段表缺口/size 不符/中段全零/SHA 不符/SHA 正确）。</summary>
    [Theory]
    [InlineData("coverage_pass")]
    [InlineData("segment_gap")]
    [InlineData("size_mismatch")]
    [InlineData("zero_hole")]
    [InlineData("sha_bad")]
    [InlineData("sha_good")]
    public async Task Integrity_Verify_Branches(string scenario)
    {
        var dir = TempRoot.NewDir("swdm-dl1-intg-" + scenario + "-"); // DL-9: 可写基目录注入
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "f.bin");
        const long len = 64 * 1024;
        var data = new byte[len];
        for (var i = 0; i < len; i++) data[i] = (byte)(i % 251 + 1); // 非零确定性（避免零洞误报）
        var segs = FourSegments(len).Select(s => s with { Done = true }).ToList();

        switch (scenario)
        {
            case "coverage_pass":
                await File.WriteAllBytesAsync(path, data);
                var rp = await DownloadIntegrity.VerifyAsync(path, len, segs, null);
                Assert.True(rp.Ok, rp.Failure);
                break;
            case "segment_gap":
                await File.WriteAllBytesAsync(path, data);
                var rg = await DownloadIntegrity.VerifyAsync(path, len, segs.Take(3).ToList(), null);
                Assert.False(rg.Ok);
                break;
            case "size_mismatch":
                await File.WriteAllBytesAsync(path, data);
                var rs = await DownloadIntegrity.VerifyAsync(path, len + 1, segs, null);
                Assert.False(rs.Ok);
                break;
            case "zero_hole":
                var expectedHash = Convert.ToHexString(SHA256.HashData(data));
                Array.Clear(data, 16384, 16384); // 第 2 段全零
                await File.WriteAllBytesAsync(path, data);
                var rz = await DownloadIntegrity.VerifyAsync(path, len, segs, expectedHash);
                Assert.False(rz.Ok);
                break;
            case "sha_bad":
                await File.WriteAllBytesAsync(path, data);
                var rb = await DownloadIntegrity.VerifyAsync(path, len, segs, "00");
                Assert.False(rb.Ok);
                break;
            case "sha_good":
                await File.WriteAllBytesAsync(path, data);
                var rsg = await DownloadIntegrity.VerifyAsync(path, len, segs,
                    Convert.ToHexString(SHA256.HashData(data)));
                Assert.True(rsg.Ok, rsg.Failure);
                break;
        }
    }

    /// <summary>c 修复：Delete 失败不逃逸（独占句柄占住 .download）。</summary>
    [Fact]
    public async Task ResumeStore_Delete_Failure_Does_Not_Throw()
    {
        var dest = TempPath("del.bin");
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        var store = new JsonResumeStore();
        await File.WriteAllTextAsync(dest + ".download", "x");

        // FileShare.Read 不允许删除 → File.Delete 抛 IOException；Delete 不得逃逸
        using (var hold = new FileStream(dest + ".download", FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            store.Delete(dest);
            Assert.True(hold.CanRead);
        }
        Assert.True(File.Exists(dest + ".download")); // 删除失败=文件仍在（不破坏）

        store.Delete(dest); // 句柄释放后正常删除
        Assert.False(File.Exists(dest + ".download"));
    }

    private static List<Segment> FourSegments(long total = BigSize)
    {
        var per = total / 4;
        var list = new List<Segment>();
        for (var i = 0; i < 4; i++) list.Add(new Segment(i * per, i == 3 ? total : (i + 1) * per));
        return list;
    }

    private static string TempPath(string name) // DL-9: 可写基目录注入
        => TempRoot.NewFilePath("swdm-dl1-", name);

    public void Dispose()
    {
        try { _app.StopAsync().Wait(TimeSpan.FromSeconds(5)); } catch { }
        (_app as IDisposable).Dispose();
    }
}

/// <summary>
/// 硬 kill 时序模拟（IOffsetFileWriter 假实现）：
/// - WriteAt 的字节只进内存缓冲（=FileStream 托管缓冲，不落盘）
/// - FlushAsync 才真正写盘（段完成 flush 语义的触发点）
/// - DisposeAsync **丢弃**未 flush 缓冲（=进程被杀：kill 时缓冲必丢，也不会有 Dispose 冲刷）
/// 复合 ct 软取消路径（PersistAsync 已把 Done 元数据原子落盘）= 「Done 已落盘 / 字节未落盘」的完整硬 kill 语义。
/// </summary>
internal sealed class BufferedKillWriter : IOffsetFileWriter
{
    private readonly FileStream _file;
    private readonly List<(long Offset, byte[] Data)> _pending = new();
    private readonly object _gate = new();

    public long Length => _file.Length;

    public BufferedKillWriter(string path, long length)
    {
        _file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.None, bufferSize: 64 * 1024, useAsync: true);
        if (_file.Length != length) _file.SetLength(length);
    }

    public Task WriteAtAsync(long offset, ReadOnlyMemory<byte> data, CancellationToken ct = default)
    {
        // 模拟 FileStream 写缓冲：字节只进托管缓冲，不落盘
        lock (_gate) _pending.Add((offset, data.ToArray()));
        return Task.CompletedTask;
    }

    public async Task FlushAsync(CancellationToken ct = default)
    {
        List<(long Offset, byte[] Data)> snapshot;
        lock (_gate) snapshot = _pending.ToList();
        foreach (var (offset, data) in snapshot)
        {
            _file.Seek(offset, SeekOrigin.Begin);
            await _file.WriteAsync(data, ct).ConfigureAwait(false);
        }
        lock (_gate) _pending.Clear();
        await _file.FlushAsync(ct).ConfigureAwait(false); // 冲到磁盘（同 OffsetFileWriter.FlushAsync 语义）
    }

    public async Task<byte[]> ReadAtAsync(long offset, int count, CancellationToken ct = default)
    {
        // FileStream 同句柄读=先冲写缓冲再读（真实语义）
        await FlushAsync(ct).ConfigureAwait(false);
        _file.Seek(offset, SeekOrigin.Begin);
        var buffer = new byte[count];
        var read = 0;
        while (read < count)
        {
            var n = await _file.ReadAsync(buffer.AsMemory(read), ct).ConfigureAwait(false);
            if (n <= 0) break;
            read += n;
        }
        Array.Resize(ref buffer, read);
        return buffer;
    }

    public Task CompleteAsync(CancellationToken ct = default) => FlushAsync(ct);

    public ValueTask DisposeAsync()
    {
        // 硬 kill 语义：未 flush 缓冲**丢弃**（不写盘=进程被杀）
        lock (_gate) _pending.Clear();
        return _file.DisposeAsync();
    }
}
