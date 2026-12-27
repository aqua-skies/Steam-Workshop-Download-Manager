// SN-9 价格通道测试基础设施：HTTP 桩、熔断记录桩、取消假钟。
// 不含 [Fact]/[Theory]——xUnit 不扫描，仅供同域测试复用。
using System.Net;
using System.Text;
using Swdm2.Steam.Resilience;

namespace Swdm2.Steam.Tests.Prices;

/// <summary>
/// HTTP 桩：排队 canned 响应、计数请求、抓 body 与头。
/// 与 Community 域 CountingStub（loopback TcpListener）不同——Prices 域是 key 认证的普通 JSON API，
/// HttpMessageHandler 桩更轻、无端口占用、请求体/头可直接断言。
/// </summary>
internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Queue<(int StatusCode, string Body)> _responses = new();

    public List<HttpRequestMessage> Requests { get; } = new();

    public List<string> RequestBodies { get; } = new();

    /// <summary>已发送请求数（含被取消的尝试）。</summary>
    public int CallCount => Requests.Count;

    /// <summary>排队一条 canned 响应。</summary>
    public void Enqueue(int statusCode, string body) => _responses.Enqueue((statusCode, body));

    /// <summary>排队 200 响应。</summary>
    public void EnqueueOk(string body) => Enqueue(200, body);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Requests.Add(request);
        RequestBodies.Add(request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));

        if (_responses.Count == 0)
        {
            throw new InvalidOperationException(
                "StubHttpMessageHandler: 响应队列空——测试用例 canned 响应排队不足。");
        }

        var (statusCode, body) = _responses.Dequeue();
        return new HttpResponseMessage((HttpStatusCode)statusCode)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
    }
}

/// <summary>熔断记录桩：开态可控、Success/Failure 记账可断言。</summary>
internal sealed class RecordingCircuitBreaker : ICircuitBreaker
{
    public bool Open { get; set; }

    public List<string> SuccessBuckets { get; } = new();

    public List<string> FailureBuckets { get; } = new();

    public bool IsOpen(string bucket) => Open;

    public void RecordSuccess(string bucket) => SuccessBuckets.Add(bucket);

    public void RecordFailure(string bucket) => FailureBuckets.Add(bucket);
}

/// <summary>DelayAsync 立即抛 OperationCanceledException 的假钟（测限流门等待期取消路径）。</summary>
internal sealed class CancelingTimeProvider : ITimeProvider
{
    public DateTime UtcNow => new DateTime(2026, 10, 2, 12, 0, 0, DateTimeKind.Utc);

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}
