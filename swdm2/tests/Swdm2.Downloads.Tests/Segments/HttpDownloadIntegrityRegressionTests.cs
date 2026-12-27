using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Swdm2.Core.Results;
using Swdm2.Downloads.Segments;
using Xunit;

namespace Swdm2.Downloads.Tests.Segments;

public sealed class HttpDownloadIntegrityRegressionTests
{
    private static readonly byte[] Payload = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();

    [Fact]
    public async Task Each_Segment_Is_Requested_Exactly_Once()
    {
        var requests = new ConcurrentBag<string>();
        using var http = Client(request =>
        {
            var range = request.Headers.Range!.Ranges.Single();
            requests.Add($"{range.From}-{range.To}");
            return RangeResponse(range.From!.Value, range.To!.Value);
        });
        var path = TempRoot.NewFilePath("swdm-integrity-", "once.bin");
        var downloader = new HttpSegmentDownloader(http, new JsonResumeStore(), 4) { MinSegmentBytes = 64 };
        var result = await downloader.DownloadAsync(new("https://example.test/file", path));
        Assert.True(result.IsOk);
        Assert.Equal(5, requests.Count); // one probe plus four segments
        Assert.All(requests.GroupBy(x => x), group => Assert.Single(group));
        Assert.Equal(Payload, await File.ReadAllBytesAsync(path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Invalid_ContentRange_Is_Never_Delivered(bool wrongTotal)
    {
        using var http = Client(request =>
        {
            var range = request.Headers.Range!.Ranges.Single();
            var response = RangeResponse(range.From!.Value, range.To!.Value);
            if (range.To != 0)
                response.Content.Headers.ContentRange = wrongTotal
                    ? new ContentRangeHeaderValue(range.From.Value, range.To.Value, Payload.Length + 1)
                    : new ContentRangeHeaderValue(range.From.Value + 1, range.To.Value + 1, Payload.Length + 1);
            return response;
        });
        var path = TempRoot.NewFilePath("swdm-integrity-", "invalid-range.bin");
        var result = await new HttpSegmentDownloader(http, new JsonResumeStore(), 1)
            .DownloadAsync(new("https://example.test/file", path));
        Assert.Equal(SteamError.InvalidChecksum, result.Error);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Server_Ignores_Range_After_Probe_Falls_Back_To_Full_Stream()
    {
        using var http = Client(request => request.Headers.Range?.Ranges.Single().To == 0
            ? RangeResponse(0, 0)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Payload) });
        var path = TempRoot.NewFilePath("swdm-integrity-", "fallback.bin");
        var result = await new HttpSegmentDownloader(http, new JsonResumeStore(), 4) { MinSegmentBytes = 64 }
            .DownloadAsync(new("https://example.test/file", path));
        Assert.True(result.IsOk);
        Assert.Equal(Payload, await File.ReadAllBytesAsync(path));
    }

    [Fact]
    public async Task Malformed_Probe_Does_Not_Treat_Partial_Length_As_Full_Length()
    {
        var calls = 0;
        using var http = Client(_ =>
        {
            calls++;
            var response = RangeResponse(1, 1);
            return response;
        });
        var path = TempRoot.NewFilePath("swdm-integrity-", "bad-probe.bin");
        var result = await new HttpSegmentDownloader(http, new JsonResumeStore())
            .DownloadAsync(new("https://example.test/file", path));
        Assert.False(result.IsOk);
        Assert.Equal(1, calls);
        Assert.False(File.Exists(path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Segment_Body_Must_Exactly_Match_Declared_Range(bool extraByte)
    {
        using var http = Client(request =>
        {
            var range = request.Headers.Range!.Ranges.Single();
            var response = RangeResponse(range.From!.Value, range.To!.Value);
            if (range.To != 0)
            {
                response.Content = new ByteArrayContent(extraByte ? Payload.Concat(new byte[] { 1 }).ToArray() : Payload[..^1]);
                response.Content.Headers.ContentRange = new ContentRangeHeaderValue(0, Payload.Length - 1, Payload.Length);
                // Lie about Content-Length so validation must inspect the actual stream length.
                response.Content.Headers.ContentLength = Payload.Length;
            }
            return response;
        });
        var path = TempRoot.NewFilePath("swdm-integrity-", "body-range.bin");
        var result = await new HttpSegmentDownloader(http, new JsonResumeStore(), 1)
            .DownloadAsync(new("https://example.test/file", path));
        Assert.Equal(SteamError.InvalidChecksum, result.Error);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Same_Url_And_Length_Without_Validator_Does_Not_Reuse_Completed_Bytes()
    {
        var path = TempRoot.NewFilePath("swdm-integrity-", "no-validator.bin");
        await File.WriteAllBytesAsync(path, new byte[Payload.Length]);
        var store = new JsonResumeStore();
        await store.SaveAsync(path, new ResumeMetadata("https://example.test/file", Payload.Length,
            null, null, Payload.Length, new[] { new Segment(0, Payload.Length) { Done = true } }, null));
        var segmentCalls = 0;
        using var http = Client(request =>
        {
            var range = request.Headers.Range!.Ranges.Single();
            if (range.To != 0) segmentCalls++;
            var response = RangeResponse(range.From!.Value, range.To!.Value);
            response.Headers.ETag = null;
            return response;
        });
        var result = await new HttpSegmentDownloader(http, store, 1)
            .DownloadAsync(new("https://example.test/file", path));
        Assert.True(result.IsOk);
        Assert.Equal(1, segmentCalls);
        Assert.Equal(Payload, await File.ReadAllBytesAsync(path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Single_Stream_Enforces_Hash_And_Length(bool shortBody)
    {
        using var http = Client(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Payload) };
            if (shortBody) response.Content.Headers.ContentLength = Payload.Length + 1;
            return response;
        });
        var path = TempRoot.NewFilePath("swdm-integrity-", "single.bin");
        var result = await new HttpSegmentDownloader(http, new JsonResumeStore())
            .DownloadAsync(new("https://example.test/file", path, ExpectedSha256: shortBody ? null : new string('0', 64)));
        Assert.Equal(SteamError.InvalidChecksum, result.Error);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Zero_Filled_File_With_Trusted_Hash_Is_Valid()
    {
        var bytes = new byte[256];
        var path = TempRoot.NewFilePath("swdm-integrity-", "zeros.bin");
        await File.WriteAllBytesAsync(path, bytes);
        var result = await DownloadIntegrity.VerifyAsync(path, bytes.Length,
            new[] { new Segment(0, bytes.Length) { Done = true } }, Convert.ToHexString(SHA256.HashData(bytes)));
        Assert.True(result.Ok, result.Failure);
    }

    [Fact]
    public async Task Single_Stream_Read_Uses_Request_Timeout()
    {
        using var http = Client(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new WaitingStream()) });
        var path = TempRoot.NewFilePath("swdm-integrity-", "timeout.bin");
        var result = await new HttpSegmentDownloader(http, new JsonResumeStore(), requestTimeout: TimeSpan.FromMilliseconds(30))
            .DownloadAsync(new("https://example.test/file", path)).WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(SteamError.Timeout, result.Error);
    }

    [Fact]
    public void Restored_Completed_Segment_Is_Not_Acquired_Again()
    {
        var planner = new SegmentPlanner(128, 2, 64);
        planner.Complete(new Segment(0, 64));
        Assert.Equal(new Segment(64, 128), planner.TryAcquire());
        Assert.Null(planner.TryAcquire());
    }

    private static HttpResponseMessage RangeResponse(long from, long to)
    {
        var response = new HttpResponseMessage(HttpStatusCode.PartialContent)
        {
            Content = new ByteArrayContent(Payload[(int)from..((int)to + 1)])
        };
        // RFC range support is established by 206 + Content-Range; Accept-Ranges is optional.
        response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, Payload.Length);
        response.Headers.ETag = new EntityTagHeaderValue("\"fixture\"");
        return response;
    }

    private static HttpClient Client(Func<HttpRequestMessage, HttpResponseMessage> send) => new(new Handler(send));

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(send(request));
    }

    private sealed class WaitingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
