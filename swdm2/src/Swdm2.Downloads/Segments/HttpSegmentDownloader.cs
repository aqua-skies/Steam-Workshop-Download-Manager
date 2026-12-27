using System.Diagnostics;
using System.Collections.Concurrent;
using System.Net.Http.Headers;
using Swdm2.Core.Results;
using Swdm2.Downloads.Disk;
using Swdm2.Downloads.Limiter;

namespace Swdm2.Downloads.Segments;

/// <summary>
/// HTTP 直链分段下载器（D4.5,spec §3.3 Segments):
/// - Range 探测（GET bytes=0-0):206→分段；200(+Accept-Ranges 缺失/单流语义）→回退单流（D6)
/// - in-half division:并发 worker 取段（连接复用=同 HttpClient)
/// - 重叠字节比对（段起点回退 16B,与已写区段比对=续传起点校验，D5)
/// - .download 续存（每段完成原子写）；续传前校验服务器（ETag/Last-Modified 匹配+Range 支持）
/// - kill（ct 取消）后重新调用=续传成功（未完成段重下；已完成段不重下）
/// 沙箱测试=本地 Kestrel fixture（禁公网）。
/// </summary>
public sealed class HttpSegmentDownloader
{
    /// <summary>⚠️[D4.8 已锁定=16] 重叠字节数（拼接点校验，D5;spec 16-64 区间；本地 Kestrel 实测 16/32/64 全过+全字节匹配→取最小省带宽）。</summary>
    public const int OverlapBytes = 16;

    /// <summary>DL-1(PCL2 §1.3 范本)：final checksum 失败后整段重试上限（合并校验失败重试≤3→删文件重下）。</summary>
    public const int IntegrityRetryLimit = 3;

    private readonly HttpClient _client;
    private readonly IResumeStore _store;
    private readonly int _maxParallel;
    private readonly SemaphoreSlim _persistGate = new(1, 1);

    /// <summary>测试/诊断 seam（生产=null=真链）。</summary>
    internal Func<HttpSegmentDownloader, HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? SendFunc { get; set; }

    /// <summary>稀疏分配器 seam（生产=null=默认 SparseFileAllocator;注入假=模拟 exFAT 降级）。</summary>
    internal ISparseFileAllocator? Allocator { get; set; }

    /// <summary>DL-1 测试 seam：偏移写器工厂（null=默认 OffsetFileWriter;注入 BufferedKillWriter=硬 kill 时序模拟）。</summary>
    internal Func<string, long, IOffsetFileWriter>? WriterFactory { get; set; }

    /// <summary>DL-1 测试 seam：最小段长（null=SegmentPlanner.DefaultMinSegmentBytes;测试=小段以跑多段 kill 窗）。</summary>
    internal long? MinSegmentBytes { get; set; }

    /// <summary>D4.7 限速双点之一：HTTP 读流点（null=不限速）。</summary>
    internal ISpeedLimiter? Limiter { get; set; }

    public HttpSegmentDownloader(HttpClient client, IResumeStore store, int? maxParallel = null,
        ISpeedLimiter? limiter = null, TimeSpan? requestTimeout = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _maxParallel = Math.Clamp(maxParallel ?? SegmentPlanner.DefaultMaxSegments, 1, 64);
        Limiter = limiter;
        RequestTimeout = requestTimeout ?? TimeSpan.FromSeconds(30);
    }

    /// <summary>⚠️[D4.8 标定] 段请求超时（慢端点错误率拐点测量用；默认 30s)。</summary>
    public TimeSpan RequestTimeout { get; set; }

    /// <summary>⚠️[D4.8 标定] 重叠字节（拼接点校验 D5;默认=OverlapBytes 常量 16;16-64 spec 区间实测锁定）。</summary>
    public int Overlap { get; set; } = OverlapBytes;

    /// <summary>下载（分段或单流；progress=累计字节）。</summary>
    public async Task<Result<long, SteamError>> DownloadAsync(
        HttpDownloadRequest request, IProgress<long>? progress = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Overlap < 0) throw new ArgumentOutOfRangeException(nameof(Overlap));

        RangeProbe probe;
        try { probe = await ProbeAsync(request.Url, ct).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            return Result<long, SteamError>.Fail(ct.IsCancellationRequested ? SteamError.Cancelled : SteamError.Timeout);
        }
        if (probe.Failed)
            return Result<long, SteamError>.Fail(SteamError.Network);

        var dest = request.DestinationPath;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(dest))!);

        // 单流回退（不支持 Range / 无总长）
        if (!probe.SupportsRanges || probe.TotalBytes is null or <= 0)
            return await DownloadSingleStreamAsync(request, probe, progress, ct).ConfigureAwait(false);

        var total = probe.TotalBytes.Value;

        // DL-1(b): final checksum 失败→purge 产物+续存→整段重试 ≤ IntegrityRetryLimit 次（PCL2 范本）；
        // 其余错误（取消/超时/网络）直接返回，不重试（语义不混淆）。
        for (var attempt = 1; attempt <= IntegrityRetryLimit; attempt++)
        {
            if (ct.IsCancellationRequested) return Result<long, SteamError>.Fail(SteamError.Cancelled);
            Result<long, SteamError> core;
            try { core = await DownloadSegmentedAsync(request, probe, total, progress, ct).ConfigureAwait(false); }
            catch (RangeNotSupportedException)
            {
                PurgeArtifact(dest);
                return await DownloadSingleStreamAsync(request, probe, progress, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return Result<long, SteamError>.Fail(ct.IsCancellationRequested ? SteamError.Cancelled : SteamError.Timeout);
            }
            if (core.IsOk) return Result<long, SteamError>.Ok(total);
            if (core.Error != SteamError.InvalidChecksum) return core;

            // 校验失败：清产物+续存（强制下次全量重下，杜绝空洞文件交付；绝不清缓存目录=PCL2 反面教材避开）
            PurgeArtifact(dest);
            if (attempt == IntegrityRetryLimit)
                return Result<long, SteamError>.Fail(SteamError.InvalidChecksum); // 重试耗尽
        }

        return Result<long, SteamError>.Fail(SteamError.InvalidChecksum); // 不可达（循环内必返回）
    }

    /// <summary>DL-1(b): 校验失败清理——删产物文件+续存（best-effort；残留由下次 isResume/SetLength 覆写治理）。</summary>
    private void PurgeArtifact(string dest)
    {
        try { if (File.Exists(dest)) File.Delete(dest); }
        catch (Exception ex)
        {
            // 产物删除失败不阻断重试循环（占用/权限场景）；诊断留痕，不静默
            Debug.WriteLine($"[DL1-Purge] 产物删除失败（忽略继续）: {dest}: {ex.Message}");
        }
        _store.Delete(dest); // 续存删除（Delete 内已 try 包缠=c 修复）
    }

    /// <summary>
    /// 分段下载主体（DL-1: DownloadAsync attempt 循环内单跑）。
    /// 返回 InvalidChecksum=final checksum 失败（上层 purge 后重试）；Cancelled/Timeout/Network=直接返回。
    /// </summary>
    private async Task<Result<long, SteamError>> DownloadSegmentedAsync(
        HttpDownloadRequest request, RangeProbe probe, long total, IProgress<long>? progress, CancellationToken ct)
    {
        var dest = request.DestinationPath;

        // 续传：校验服务器与段表一致
        var resumed = _store.Load(dest);
        Segment[]? doneSegments = null;
        if (resumed is { } meta
            && meta.Url == request.Url
            && meta.TotalBytes == total
            && meta.Segments is not null
            && EtagMatches(meta, probe))
        {
            doneSegments = meta.Segments.Where(s => s is not null && s.Done).Distinct().ToArray();
            if (doneSegments.Length > 0 && File.Exists(dest))
            {
                var fi = new FileInfo(dest);
                if (fi.Length != total) doneSegments = null;
            }
            else doneSegments = null;
        }

        // D4.6 磁盘域：稀疏占位（NTFS）+偏移直写器（exFAT 降级由分配器返回 Method 标注）
        // isResume=文件已存在（部分下载/续传=下载期文件复用，D8 不可逆护栏放行）
        var allocation = await (Allocator ?? new SparseFileAllocator()).AllocateForDownloadAsync(
            dest, total, isResume: File.Exists(dest), ct).ConfigureAwait(false);
        var writer = WriterFactory?.Invoke(dest, total) ?? new OffsetFileWriter(dest, total);

        var planner = new SegmentPlanner(total, _maxParallel, MinSegmentBytes);
        var doneSet = new ConcurrentDictionary<long, long>(); // start→end 已完成
        var received = 0L;

        if (doneSegments is not null)
        {
            foreach (var s in doneSegments)
            {
                if (!planner.Snapshot.Any(p => p.Start == s.Start && p.End == s.End)) continue;
                planner.Complete(s);
                doneSet[s.Start] = s.End;
                received += s.Length;
            }
            progress?.Report(received);
        }

        var workers = new List<Task>();
        var workerCount = Math.Min(_maxParallel, Math.Max(1, planner.Snapshot.Count(s => !s.Done)));
        for (var i = 0; i < workerCount; i++)
        {
            workers.Add(Task.Run(async () =>
            {
                while (!ct.IsCancellationRequested)
                {
                    var seg = planner.TryAcquire();
                    if (seg is null) return;
                    await DownloadSegmentAsync(writer, request.Url, seg, total, probe, doneSet, ct).ConfigureAwait(false);
                    // DL-1(a): 段完成 flush 语义——字节落盘后才允许标 Done（顺序不变量：
                    // .download 出现 Done ⇒ 该段字节已落盘；硬 kill 至多丢在途未完成段缓冲）
                    await writer.FlushAsync(ct).ConfigureAwait(false);
                    planner.Complete(seg);
                    doneSet[seg.Start] = seg.End;
                    Interlocked.Add(ref received, seg.Length);
                    progress?.Report(Interlocked.Read(ref received));
                    await PersistAsync(dest, request, total, planner, probe).ConfigureAwait(false);
                }
            }, ct));
        }

        try
        {
            try
            {
                await Task.WhenAll(workers).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                await PersistAsync(dest, request, total, planner, probe)
                    .ConfigureAwait(false);
                return Result<long, SteamError>.Fail(SteamError.Cancelled); // kill=续存已落盘，下次续传
            }
            catch (OperationCanceledException)
            {
                // D4.8: 请求超时作用域触发（用户未取消）→Timeout 优雅失败而非异常逃逸
                await PersistAsync(dest, request, total, planner, probe)
                    .ConfigureAwait(false);
                return Result<long, SteamError>.Fail(SteamError.Timeout);
            }
            catch (InvalidDataException)
            {
                return Result<long, SteamError>.Fail(SteamError.InvalidChecksum);
            }
            catch (HttpRequestException)
            {
                return Result<long, SteamError>.Fail(SteamError.Network);
            }
            catch (HttpIOException)
            {
                return Result<long, SteamError>.Fail(SteamError.Network);
            }

            ct.ThrowIfCancellationRequested();
            if (!planner.AllDone)
                return Result<long, SteamError>.Fail(SteamError.Network);

            await writer.CompleteAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            // DL-1: writer 必须先于 final checksum 释放——FileShare.None 写句柄与校验的只读访问冲突
            // （同进程共享违例，Windows 文案泛称"another process"；释放后文件方可自由读取/删除）
            await writer.DisposeAsync().ConfigureAwait(false);
        }

        // Writer released before verification: size, complete range coverage and optional SHA256.
        var integrity = await DownloadIntegrity.VerifyAsync(dest, total, planner.Snapshot,
            request.ExpectedSha256, ct).ConfigureAwait(false);
        if (!integrity.Ok)
        {
            // 失败原因留痕（不静默）：上层 purge+重试，耗尽返 InvalidChecksum
            Debug.WriteLine($"[DL1-Integrity] final checksum 失败: {integrity.Failure}");
            return Result<long, SteamError>.Fail(SteamError.InvalidChecksum);
        }

        _store.Delete(dest);
        return Result<long, SteamError>.Ok(total);
    }

    // ---------- 内步 ----------

    private async Task<RangeProbe> ProbeAsync(string url, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Range = new RangeHeaderValue(0, 0); // bytes=0-0
            using var scope = CreateRequestScope(ct);
            var resp = await SendAsync(req, scope.Token).ConfigureAwait(false);
            var ok = resp.IsSuccessStatusCode;
            var supports = resp.StatusCode == System.Net.HttpStatusCode.PartialContent
                           && resp.Content.Headers.ContentRange is { From: 0, To: 0, Length: > 0 };
            var total = supports ? resp.Content.Headers.ContentRange?.Length : resp.Content.Headers.ContentLength;
            var etag = respETag(resp);
            var lastMod = respLastModified(resp);
            resp.Dispose();
            if (!ok || (resp.StatusCode == System.Net.HttpStatusCode.PartialContent && !supports))
                return new RangeProbe(false, null, null, null) { Failed = true };
            return new RangeProbe(supports, total, etag, lastMod);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or HttpIOException)
        {
            return new RangeProbe(false, null, null, null) { Failed = true };
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        if (SendFunc is not null) return await SendFunc(this, req, ct).ConfigureAwait(false);
        return await _client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
    }

    /// <summary>请求级超时作用域（D4.8:读流也纳入超时，否则慢端点超时只作用于 header 阶段=判别失真）。</summary>
    internal CancellationTokenSource CreateRequestScope(CancellationToken ct)
    {
        var scope = CancellationTokenSource.CreateLinkedTokenSource(ct);
        scope.CancelAfter(RequestTimeout);
        return scope;
    }

    private static string? respETag(HttpResponseMessage r) => r.Headers.ETag?.ToString();
    private static string? respLastModified(HttpResponseMessage r)
        => r.Content.Headers.LastModified?.ToString("R");

    private static bool EtagMatches(ResumeMetadata meta, RangeProbe probe)
    {
        if (!string.IsNullOrEmpty(meta.ETag))
            return !meta.ETag.StartsWith("W/", StringComparison.OrdinalIgnoreCase)
                && string.Equals(meta.ETag, probe.ETag, StringComparison.Ordinal);
        if (!string.IsNullOrEmpty(meta.LastModified) && !string.IsNullOrEmpty(probe.LastModified))
            return string.Equals(meta.LastModified, probe.LastModified, StringComparison.Ordinal);
        return false; // Without a validator the same URL and size do not prove identical content.
    }

    /// <summary>单流回退（200-not-206 / 无 Range 支持，D6)。</summary>
    private async Task<Result<long, SteamError>> DownloadSingleStreamAsync(
        HttpDownloadRequest request, RangeProbe probe, IProgress<long>? progress, CancellationToken ct)
    {
        try
        {
        using var req = new HttpRequestMessage(HttpMethod.Get, request.Url);
        using var reqScope = CreateRequestScope(ct); // D4.8: 超时含读流
        using var resp = await SendAsync(req, reqScope.Token).ConfigureAwait(false);
        if (resp.StatusCode != System.Net.HttpStatusCode.OK)
            return Result<long, SteamError>.Fail(SteamError.Network);
        await using var src = await resp.Content.ReadAsStreamAsync(reqScope.Token).ConfigureAwait(false);
        long received = 0;
        await using (var file = new FileStream(request.DestinationPath, FileMode.Create, FileAccess.Write,
            FileShare.None, bufferSize: 65536, useAsync: true))
        {
        var buffer = new byte[65536];
        int read;
        while ((read = await src.ReadAsync(buffer, reqScope.Token).ConfigureAwait(false)) > 0)
        {
            await file.WriteAsync(buffer.AsMemory(0, read), reqScope.Token).ConfigureAwait(false);
            received += read;
            // D4.7 限速双点之一：单流回退同样读流节流（一致性）
            if (Limiter is not null) await Limiter.WaitAsync(read, reqScope.Token).ConfigureAwait(false);
            progress?.Report(received);
        }
        // DL-1(a): 显式落盘（单流无续存跳过向量，FlushAsync=确定性交付）
        await file.FlushAsync(reqScope.Token).ConfigureAwait(false);
        }
        var expectedLength = resp.Content.Headers.ContentLength ?? probe.TotalBytes ?? received;
        var integrity = await DownloadIntegrity.VerifyAsync(request.DestinationPath, expectedLength,
            new[] { new Segment(0, received) { Done = true } }, request.ExpectedSha256, reqScope.Token)
            .ConfigureAwait(false);
        if (!integrity.Ok)
        {
            PurgeArtifact(request.DestinationPath);
            return Result<long, SteamError>.Fail(SteamError.InvalidChecksum);
        }
        _store.Delete(request.DestinationPath);
        return Result<long, SteamError>.Ok(received);
        }
        catch (OperationCanceledException)
        {
            return Result<long, SteamError>.Fail(ct.IsCancellationRequested ? SteamError.Cancelled : SteamError.Timeout);
        }
        catch (HttpRequestException)
        {
            return Result<long, SteamError>.Fail(SteamError.Network);
        }
        catch (HttpIOException)
        {
            return Result<long, SteamError>.Fail(SteamError.Network);
        }
    }

    /// <summary>单段下载+重叠字节比对（续传起点校验，D5)+偏移直写。</summary>
    private async Task DownloadSegmentAsync(
        IOffsetFileWriter file, string url, Segment seg, long total, RangeProbe probe,
        ConcurrentDictionary<long, long> doneSet, CancellationToken ct)
    {
        // 重叠：起点回退 OverlapBytes（前段已写则比对）
        var overlapStart = Math.Max(0, seg.Start - Overlap);
        var applyOverlap = overlapStart < seg.Start && RegionIsDone(doneSet, overlapStart, seg.Start);

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Range = new RangeHeaderValue(overlapStart, seg.End - 1);
        if (EntityTagHeaderValue.TryParse(probe.ETag, out var etag) && !etag.IsWeak)
            req.Headers.IfRange = new RangeConditionHeaderValue(etag);
        else if (DateTimeOffset.TryParse(probe.LastModified, out var modified))
            req.Headers.IfRange = new RangeConditionHeaderValue(modified);
        // D4.8: 超时作用域覆盖读流（慢端点判别力）
        using var reqScope = CreateRequestScope(ct);
        var reqToken = reqScope.Token;
        using var resp = await SendAsync(req, reqToken).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        if (resp.StatusCode == System.Net.HttpStatusCode.OK) throw new RangeNotSupportedException();
        var range = resp.Content.Headers.ContentRange;
        if (resp.StatusCode != System.Net.HttpStatusCode.PartialContent
            || range is null || !string.Equals(range.Unit, "bytes", StringComparison.OrdinalIgnoreCase)
            || range.From != overlapStart || range.To != seg.End - 1 || range.Length != total
            || (resp.Content.Headers.ContentLength is { } length && length != seg.End - overlapStart))
            throw new InvalidDataException("Server returned an unexpected byte range.");
        if (probe.ETag is not null && resp.Headers.ETag is not null
            && !string.Equals(probe.ETag, respETag(resp), StringComparison.Ordinal))
            throw new InvalidDataException("Resource validator changed during download.");
        if (probe.LastModified is not null && respLastModified(resp) is { } lastModified
            && !string.Equals(probe.LastModified, lastModified, StringComparison.Ordinal))
            throw new InvalidDataException("Resource modification time changed during download.");
        await using var stream = await resp.Content.ReadAsStreamAsync(reqToken).ConfigureAwait(false);

        // Bound memory independently of the artifact size; a multi-GB segment must not
        // allocate a multi-GB byte array. A failed segment is never persisted as Done.
        var prefix = new byte[checked((int)(seg.Start - overlapStart))];
        await ReadExactlyAsync(stream, prefix, reqToken).ConfigureAwait(false);
        if (applyOverlap)
        {
            var written = await file.ReadAtAsync(overlapStart, prefix.Length, reqToken).ConfigureAwait(false);
            if (written.Length != prefix.Length) throw new InvalidDataException("Overlap region is incomplete.");
            for (var i = 0; i < written.Length; i++)
            {
                if (prefix[i] != written[i])
                    throw new InvalidDataException($"拼接点校验失败 @{overlapStart}+{i}");
            }
        }

        var buffer = new byte[64 * 1024];
        for (var position = seg.Start; position < seg.End;)
        {
            var count = (int)Math.Min(buffer.Length, seg.End - position);
            var read = await stream.ReadAsync(buffer.AsMemory(0, count), reqToken).ConfigureAwait(false);
            if (read == 0) throw new InvalidDataException($"段数据短读：{position - seg.Start}/{seg.Length}");
            if (Limiter is not null) await Limiter.WaitAsync(read, reqToken).ConfigureAwait(false);
            await file.WriteAtAsync(position, buffer.AsMemory(0, read), reqToken).ConfigureAwait(false);
            position += read;
        }
        if (await stream.ReadAsync(buffer.AsMemory(0, 1), reqToken).ConfigureAwait(false) != 0)
            throw new InvalidDataException("Range response contains bytes outside the requested range.");
    }

    private async Task ReadExactlyAsync(Stream stream, Memory<byte> buffer, CancellationToken ct)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer[offset..], ct).ConfigureAwait(false);
            if (read == 0) throw new InvalidDataException("Range overlap prefix is incomplete.");
            if (Limiter is not null) await Limiter.WaitAsync(read, ct).ConfigureAwait(false);
            offset += read;
        }
    }

    private static bool RegionIsDone(ConcurrentDictionary<long, long> doneSet, long from, long to)
    {
        foreach (var kv in doneSet)
            if (kv.Key <= from && kv.Value >= to) return true;
        return false;
    }

    private sealed class RangeNotSupportedException : Exception { }

    private async Task PersistAsync(string dest, HttpDownloadRequest request, long total,
        SegmentPlanner planner, RangeProbe probe)
    {
        await _persistGate.WaitAsync().ConfigureAwait(false);
        try
        {
            var meta = new ResumeMetadata(
                Url: request.Url, TotalBytes: total, ETag: probe.ETag, LastModified: probe.LastModified,
                FileLength: total, Segments: planner.Snapshot,
                SourcePage: request.SourcePageUrl is null && request.SourcePageParams is null ? null
                    : new SourcePageState(request.SourcePageUrl,
                        (IReadOnlyDictionary<string, string>?)request.SourcePageParams ?? new Dictionary<string, string>()));
            try { await _store.SaveAsync(dest, meta).ConfigureAwait(false); }
            catch (Exception ex) { Debug.WriteLine($"Resume metadata save failed: {ex.Message}"); }
        }
        finally { _persistGate.Release(); }
    }
}
