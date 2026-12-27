using System.Net;
using Swdm2.Downloads.Providers;
using Xunit;

namespace Swdm2.Downloads.Tests.Providers;

public sealed class HttpDirectSmallFileTests : IDisposable
{
    private readonly string _cache = Path.Combine(Path.GetTempPath(), "dl4-images-" + Guid.NewGuid().ToString("N"));
    private static readonly Uri Source = new("https://images.example.test/path/cover.png?variant=small");
    private sealed class Handler(Func<HttpResponseMessage> response) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Null(request.Headers.Range);
            return Task.FromResult(response());
        }
    }
    private sealed class NonSeekStream(byte[] bytes) : MemoryStream(bytes)
    { public override bool CanSeek => false; }
    private sealed class HangingStream : MemoryStream
    {
        public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<int> Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override bool CanSeek => false;
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        { Started.TrySetResult(true); return new ValueTask<int>(Release.Task); }
    }
    [Fact]
    public async Task Small_File_Uses_One_Get_And_Publishes_Exact_Bytes_Under_Hashed_Name()
    {
        var bytes = Enumerable.Range(0, 7000).Select(i => (byte)(i % 251)).ToArray();
        var handler = new Handler(() => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        using var http = new HttpClient(handler);
        var result = await HttpDirectProvider.DownloadSmallAsync(new(Source), http, _cache);
        Assert.True(result.IsOk); Assert.Equal(1, handler.Calls);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(result.Value!.Path));
        Assert.Equal(Path.GetFullPath(_cache), Path.GetDirectoryName(result.Value.Path));
        Assert.Matches("^[A-F0-9]{64}\\.img$", Path.GetFileName(result.Value.Path));
        Assert.Empty(Directory.GetFiles(_cache, "*.part"));
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Announced_Or_Streamed_Size_At_One_MiB_Is_Rejected_Without_Retry(bool knownLength)
    {
        var bytes = new byte[1024 * 1024];
        var handler = new Handler(() => new(HttpStatusCode.OK)
        { Content = knownLength ? new ByteArrayContent(bytes) : new StreamContent(new NonSeekStream(bytes)) });
        using var http = new HttpClient(handler);
        var result = await HttpDirectProvider.DownloadSmallAsync(new(Source), http, _cache);
        Assert.Equal(DirectFileError.TooLarge, result.Error); Assert.Equal(1, handler.Calls);
        Assert.Empty(Directory.GetFiles(_cache));
    }
    [Theory]
    [InlineData("file:///secret")]
    [InlineData("https://user:password@example.test/image")]
    [InlineData("http://127.0.0.1/image")]
    public async Task Unsafe_Source_Is_Rejected_Before_Network_Or_Disk(string url)
    {
        var handler = new Handler(() => new(HttpStatusCode.OK));
        using var http = new HttpClient(handler);
        var result = await HttpDirectProvider.DownloadSmallAsync(new(new Uri(url)), http, _cache);
        Assert.Equal(DirectFileError.InvalidRequest, result.Error);
        Assert.Equal(0, handler.Calls); Assert.False(Directory.Exists(_cache));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Noncooperative_Body_Wait_Ends_On_Deadline_Or_Caller_Cancel_And_Leaves_No_Part(bool cancel)
    {
        var stream = new HangingStream();
        var handler = new Handler(() => new(HttpStatusCode.OK) { Content = new StreamContent(stream) });
        using var http = new HttpClient(handler);
        using var caller = new CancellationTokenSource();
        try
        {
            var run = HttpDirectProvider.DownloadSmallAsync(new(Source), http, _cache,
                cancel ? TimeSpan.FromSeconds(5) : TimeSpan.FromMilliseconds(100), caller.Token);
            await stream.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
            if (cancel) caller.Cancel();
            var result = await run.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal(cancel ? DirectFileError.Cancelled : DirectFileError.Timeout, result.Error);
            Assert.Equal(1, handler.Calls); Assert.Empty(Directory.GetFiles(_cache));
        }
        finally { stream.Release.TrySetResult(0); }
    }
    [Fact]
    public async Task Nonexistent_Invalid_Cache_And_Forbidden_Response_Are_Explicit_Results()
    {
        var handler = new Handler(() => new(HttpStatusCode.Forbidden));
        using var http = new HttpClient(handler);
        var invalid = await HttpDirectProvider.DownloadSmallAsync(new(Source), http, "relative/cache");
        Assert.Equal(DirectFileError.InvalidRequest, invalid.Error); Assert.Equal(0, handler.Calls);
        var blocked = await HttpDirectProvider.DownloadSmallAsync(new(Source), http, _cache);
        Assert.Equal(DirectFileError.Blocked, blocked.Error); Assert.Equal(1, handler.Calls);
    }
    public void Dispose() { if (Directory.Exists(_cache)) Directory.Delete(_cache, true); }
}
