using System.Net;
using Swdm2.Core.Results;
using Swdm2.Steam.Prices;
using Swdm2.Steam.Tests.Resilience;
using Xunit;

namespace Swdm2.Steam.Tests.Prices;

public sealed class ItadHttpCancellationTests
{
    [Theory]
    [InlineData(false, PriceError.Timeout)]
    [InlineData(true, PriceError.Cancelled)]
    public async Task Header_Phase_Distinguishes_HttpClient_Timeout_From_Caller_Cancellation(bool cancelCaller, PriceError expected)
    {
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var caller = new CancellationTokenSource();
        using var http = new HttpClient(new Handler(async token =>
        {
            started.TrySetResult(true);
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        })) { Timeout = cancelCaller ? Timeout.InfiniteTimeSpan : TimeSpan.FromMilliseconds(50) };
        var breaker = new RecordingCircuitBreaker();
        var run = SendWithResilience(http, breaker, caller.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (cancelCaller) caller.Cancel();
        var result = await run.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(result.IsOk); Assert.Equal(expected, result.Error);
        Assert.Equal(cancelCaller, caller.IsCancellationRequested);
        AssertCircuitAccounting(breaker, cancelCaller);
    }

    [Theory]
    [InlineData(false, PriceError.Timeout)]
    [InlineData(true, PriceError.Cancelled)]
    public async Task Body_Phase_Distinguishes_Independent_Reader_Timeout_From_Caller_Cancellation(bool cancelCaller, PriceError expected)
    {
        using var caller = new CancellationTokenSource();
        using var body = new CancellableBody(independentTimeout: !cancelCaller);
        using var http = new HttpClient(new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = body })))
        { Timeout = Timeout.InfiniteTimeSpan };
        var breaker = new RecordingCircuitBreaker();
        var run = SendWithResilience(http, breaker, caller.Token);
        await body.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (cancelCaller) caller.Cancel();
        var result = await run.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(result.IsOk); Assert.Equal(expected, result.Error);
        Assert.Equal(cancelCaller, caller.IsCancellationRequested);
        Assert.True(body.CancellationObserved);
        AssertCircuitAccounting(breaker, cancelCaller);
    }

    private static void AssertCircuitAccounting(RecordingCircuitBreaker breaker, bool cancelCaller)
    {
        Assert.Empty(breaker.SuccessBuckets);
        if (cancelCaller) Assert.Empty(breaker.FailureBuckets);
        else Assert.Equal(PriceResilience.ItadBucket, Assert.Single(breaker.FailureBuckets));
    }

    private static Task<Result<ItadResponse, PriceError>> SendWithResilience(HttpClient http, RecordingCircuitBreaker breaker, CancellationToken token)
        => PriceResilience.ExecuteAsync(breaker, ct => ItadHttp.SendAsync(http, "https://example.invalid/", "/test", false, null, null,
            null, new TokenBucketRateGate(new FakeTimeProvider(), capacity: 1000, refillInterval: TimeSpan.FromSeconds(1)), ct), token);

    private sealed class Handler(Func<CancellationToken, Task<HttpResponseMessage>> run) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => run(cancellationToken);
    }

    private sealed class CancellableBody(bool independentTimeout) : HttpContent
    {
        public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool CancellationObserved { get; private set; }
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => SerializeToStreamAsync(stream, context, CancellationToken.None);
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (independentTimeout) deadline.CancelAfter(TimeSpan.FromMilliseconds(50));
            Started.TrySetResult(true);
            try { await Task.Delay(Timeout.InfiniteTimeSpan, deadline.Token); }
            catch (OperationCanceledException) { CancellationObserved = true; throw; }
        }
    }
}
