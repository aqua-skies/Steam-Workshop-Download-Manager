using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Web;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.Steam.Tests.Workshop;

/// <summary>
/// t59 D6.2 更新检查器验收（stub ISteamWebApiClient;离线逻辑层）：
/// - 批量时间戳对比（远端新→候选；旧/同→无；本地未知=诚实不报）
/// - 缺失 id 跳过；空输入直返；分块多请求；失败传播 Result Fail
/// 弹性链（指纹头/Api 桶/熔断）在 apiClient 内=SteamWebApiClientTests 覆盖，此处桩注入。
/// </summary>
[Trait("Category", "WorkshopUpdate")]
public sealed class WorkshopUpdateCheckerTests
{
    private static readonly PublishedFileId IdA = new(1001);
    private static readonly PublishedFileId IdB = new(1002);
    private static readonly PublishedFileId IdC = new(1003);

    private sealed class StubApiClient : ISteamWebApiClient
    {
        private readonly Result<IReadOnlyList<WorkshopItem>, SteamError> _result;
        public List<IReadOnlyList<PublishedFileId>> Calls { get; } = new();

        public StubApiClient(Result<IReadOnlyList<WorkshopItem>, SteamError> result) => _result = result;

        public Task<Result<IReadOnlyList<WorkshopItem>, SteamError>> GetPublishedFileDetailsBatchAsync(
            IReadOnlyList<PublishedFileId> ids, CancellationToken ct = default)
        {
            Calls.Add(ids);
            return Task.FromResult(_result);
        }

        public Task<Result<WorkshopItem, SteamError>> GetPublishedFileDetailsAsync(
            PublishedFileId id, CancellationToken ct = default) =>
            throw new NotSupportedException("更新检查只走批量端点");

        public Task<Result<CollectionDetails, SteamError>> GetCollectionDetailsAsync(
            PublishedFileId collectionId, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private static WorkshopItem Item(PublishedFileId id, DateTime updated) => new(
        id: id, appId: new AppId(4000), title: $"mod-{id.Value}")
    { LastUpdatedUtc = updated, ContentHandle = 2, FileSize = 200 };

    private static Result<IReadOnlyList<WorkshopItem>, SteamError> OkBatch(params WorkshopItem[] items) =>
        Result<IReadOnlyList<WorkshopItem>, SteamError>.Ok(items);

    [Fact]
    public async Task Remote_Newer_Than_Local_Produces_Candidate()
    {
        var remote = new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
        var local = remote.AddDays(-2);
        var stub = new StubApiClient(OkBatch(Item(IdA, remote)));
        var checker = new WorkshopUpdateChecker(stub);

        var result = await checker.CheckUpdatesAsync(new[]
        {
            new InstalledModSnapshot(IdA, local, 1, 100, true, new AppId(4000)),
        });

        Assert.True(result.IsOk);
        var c = Assert.Single(result.Value!);
        Assert.Equal(IdA, c.ItemId);
        Assert.Equal(remote, c.RemoteLastUpdatedUtc);
        Assert.Equal(local, c.LocalLastUpdatedUtc);
        Assert.NotNull(c.RemoteItem);
    }

    [Fact]
    public async Task Local_Equal_Or_Newer_Produces_Nothing()
    {
        var t = new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
        var stub = new StubApiClient(OkBatch(Item(IdA, t)));
        var checker = new WorkshopUpdateChecker(stub);

        var same = await checker.CheckUpdatesAsync(new[] { new InstalledModSnapshot(IdA, t, 1, 100, true, new AppId(4000)) });
        Assert.True(same.IsOk);
        Assert.Empty(same.Value!);

        var newer = await checker.CheckUpdatesAsync(
            new[] { new InstalledModSnapshot(IdA, t.AddMinutes(1), 1, 100, true, new AppId(4000)) });
        Assert.True(newer.IsOk);
        Assert.Empty(newer.Value!);
    }

    /// <summary>本地时间戳未知（t51 轻扫现状）=诚实不报假更新（1.x 学费对照）。</summary>
    [Fact]
    public async Task Unknown_Local_Timestamp_Not_Reported_Honestly()
    {
        var remote = new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
        var stub = new StubApiClient(OkBatch(Item(IdA, remote)));
        var checker = new WorkshopUpdateChecker(stub);

        var result = await checker.CheckUpdatesAsync(new[]
        {
            new InstalledModSnapshot(IdA, null), // 本地未知
        });
        Assert.True(result.IsOk);
        Assert.Empty(result.Value!); // 宁可漏不谎报
    }

    /// <summary>远端不返回该 id（或端点无此条目）=缺失跳过。</summary>
    [Fact]
    public async Task Id_Not_In_Response_Skipped()
    {
        var stub = new StubApiClient(OkBatch(Item(IdC, DateTime.UtcNow)));
        var checker = new WorkshopUpdateChecker(stub);
        var result = await checker.CheckUpdatesAsync(new[]
        {
            new InstalledModSnapshot(IdA, DateTime.UtcNow.AddDays(-5)),
            new InstalledModSnapshot(IdB, DateTime.UtcNow.AddDays(-5)),
        });
        Assert.True(result.IsOk);
        Assert.Empty(result.Value!);
    }

    [Fact]
    public async Task Empty_Input_Returns_Empty_Without_Call()
    {
        var stub = new StubApiClient(OkBatch());
        var checker = new WorkshopUpdateChecker(stub);
        var result = await checker.CheckUpdatesAsync(Array.Empty<InstalledModSnapshot>());
        Assert.True(result.IsOk);
        Assert.Empty(result.Value!);
        Assert.Empty(stub.Calls);
    }

    [Fact]
    public async Task Batching_Chunks_At_BatchSize()
    {
        var remote = DateTime.UtcNow;
        var stub = new StubApiClient(OkBatch(Item(IdA, remote), Item(IdB, remote)));
        var checker = new WorkshopUpdateChecker(stub, batchSize: 1);

        var result = await checker.CheckUpdatesAsync(new[]
        {
            new InstalledModSnapshot(IdA, remote.AddDays(-1), 1, 100, true, new AppId(4000)),
            new InstalledModSnapshot(IdB, remote.AddDays(-1), 1, 100, true, new AppId(4000)),
        });

        Assert.True(result.IsOk);
        Assert.Equal(2, stub.Calls.Count);
        Assert.Single(stub.Calls[0]);
        Assert.Single(stub.Calls[1]);
        Assert.Equal(2, result.Value!.Count);
    }

    [Fact]
    public async Task Failure_Propagates_As_Fail()
    {
        var stub = new StubApiClient(Result<IReadOnlyList<WorkshopItem>, SteamError>
            .Fail(SteamError.RateLimited));
        var checker = new WorkshopUpdateChecker(stub);
        var result = await checker.CheckUpdatesAsync(new[]
        {
            new InstalledModSnapshot(IdA, DateTime.UtcNow.AddDays(-5)),
        });
        Assert.False(result.IsOk);
        Assert.Equal(SteamError.RateLimited, result.Error);
    }

    [Fact]
    public async Task Mixed_Batch_Only_Newer_Reported()
    {
        var t = new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
        var stub = new StubApiClient(OkBatch(
            Item(IdA, t),            // A 本地同时间=无更新
            Item(IdB, t.AddDays(3)), // B 远端新
            Item(IdC, t.AddDays(-1)) // C 远端旧于本地
        ));
        var checker = new WorkshopUpdateChecker(stub);
        var result = await checker.CheckUpdatesAsync(new[]
        {
            new InstalledModSnapshot(IdA, t, 1, 100, true, new AppId(4000)),
            new InstalledModSnapshot(IdB, t, 1, 100, true, new AppId(4000)),
            new InstalledModSnapshot(IdC, t, 1, 100, true, new AppId(4000)),
        });
        Assert.True(result.IsOk);
        var c = Assert.Single(result.Value!);
        Assert.Equal(IdB, c.ItemId);
    }
    [Fact]
    public async Task Old_Library_And_Same_Size_Without_Handle_Are_Explicitly_Unknown()
    {
        var time = DateTime.UtcNow;
        var api = new StubApiClient(OkBatch(Item(IdA, time) with { ContentHandle = null, FileSize = 100 }));
        var checker = new WorkshopUpdateChecker(api);
        var old = await checker.CheckReportAsync(new[] { new InstalledModSnapshot(IdA, GameId: new AppId(4000)) });
        Assert.Empty(old.Value!.Candidates);
        Assert.Contains("基线", old.Value.Unknown[IdA]);
        var sameSize = await checker.CheckReportAsync(new[]
            { new InstalledModSnapshot(IdA, time.AddDays(-1), null, 100, true, new AppId(4000)) });
        Assert.Empty(sameSize.Value!.Candidates);
        Assert.Contains("相同大小", sameSize.Value.Unknown[IdA]);
    }

    [Fact]
    public async Task Same_Handle_Timestamp_Edit_Is_Not_Content_Update_But_Conflicting_Size_Is_Unknown()
    {
        var time = DateTime.UtcNow;
        var checker = new WorkshopUpdateChecker(new StubApiClient(OkBatch(Item(IdA, time))));
        var same = await checker.CheckReportAsync(new[] { new InstalledModSnapshot(IdA, time.AddDays(-1), 2, 200, true) });
        Assert.Empty(same.Value!.Candidates);
        Assert.Empty(same.Value.Unknown);
        var inconsistent = await checker.CheckReportAsync(new[] { new InstalledModSnapshot(IdA, time.AddDays(-1), 2, 100, true) });
        Assert.Empty(inconsistent.Value!.Candidates);
        Assert.Contains("大小不一致", inconsistent.Value.Unknown[IdA]);
    }

    [Fact]
    public async Task Persistent_Cache_Expires_And_Manual_Refresh_Bypasses_It()
    {
        var directory = Path.Combine(Path.GetTempPath(), "swdm-update-cache-" + Guid.NewGuid().ToString("N"));
        var now = DateTimeOffset.UtcNow;
        try
        {
            var api = new StubApiClient(OkBatch(Item(IdA, now.UtcDateTime)));
            var installed = new[] { new InstalledModSnapshot(IdA, now.UtcDateTime.AddDays(-1), 1, 100, true, new AppId(4000)) };
            var cache = new WorkshopUpdateMetadataCache(directory, TimeSpan.FromMinutes(1), () => now);
            var checker = new WorkshopUpdateChecker(api, cache: cache);
            await checker.CheckReportAsync(installed);
            Assert.Single(api.Calls);
            var restarted = new WorkshopUpdateChecker(api, cache: new WorkshopUpdateMetadataCache(directory, TimeSpan.FromMinutes(1), () => now));
            await restarted.CheckReportAsync(installed);
            Assert.Single(api.Calls); // Disk, not same memory instance.
            await checker.CheckReportAsync(installed, forceRefresh: true);
            Assert.Equal(2, api.Calls.Count);
            now = now.AddMinutes(2);
            await checker.CheckReportAsync(installed);
            Assert.Equal(3, api.Calls.Count);
            using var cancel = new CancellationTokenSource();
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => checker.CheckReportAsync(installed, true, cancel.Token));
            Assert.Equal(3, api.Calls.Count);
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
    private sealed class Secondary(WorkshopItem item) : IWorkshopMetadataSource
    {
        public int Calls { get; private set; }
        public Task<Result<IReadOnlyList<WorkshopItem>, SteamError>> GetMetadataAsync(IReadOnlyList<PublishedFileId> ids, CancellationToken ct = default)
        { Calls++; return Task.FromResult(OkBatch(item)); }
    }
    [Fact]
    public async Task Dual_Source_Conflicts_Are_Unknown_And_Missing_Fields_Can_Be_Supplied()
    {
        var time = DateTime.UtcNow;
        var installed = new[] { new InstalledModSnapshot(IdA, time.AddDays(-1), 1, 100, true, new AppId(4000)) };
        var secondary = new Secondary(Item(IdA, time) with { ContentHandle = 99 });
        var conflict = new WorkshopUpdateChecker(new StubApiClient(OkBatch(Item(IdA, time))), secondary: secondary);
        var result = await conflict.CheckReportAsync(installed);
        Assert.Equal(1, secondary.Calls);
        Assert.Empty(result.Value!.Candidates);
        Assert.Contains("不一致", result.Value.Unknown[IdA]);
        var supplement = new Secondary(Item(IdA, time));
        var missing = new WorkshopUpdateChecker(new StubApiClient(OkBatch(Item(IdA, time) with
            { ContentHandle = null, FileSize = null })), secondary: supplement);
        var completed = await missing.CheckReportAsync(installed);
        Assert.Single(completed.Value!.Candidates);
        Assert.Empty(completed.Value.Unknown);
    }
    private sealed class ControlledApi : ISteamWebApiClient
    {
        public Func<IReadOnlyList<PublishedFileId>, CancellationToken, Task<Result<IReadOnlyList<WorkshopItem>, SteamError>>> Fetch { get; set; }
            = (_, _) => Task.FromResult(OkBatch());
        public Task<Result<IReadOnlyList<WorkshopItem>, SteamError>> GetPublishedFileDetailsBatchAsync(IReadOnlyList<PublishedFileId> ids, CancellationToken ct = default) => Fetch(ids, ct);
        public Task<Result<WorkshopItem, SteamError>> GetPublishedFileDetailsAsync(PublishedFileId id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Result<CollectionDetails, SteamError>> GetCollectionDetailsAsync(PublishedFileId id, CancellationToken ct = default) => throw new NotSupportedException();
    }
    private sealed class ControlledMetadata : IWorkshopMetadataSource
    {
        public int Calls { get; private set; }
        public Func<IReadOnlyList<PublishedFileId>, CancellationToken, Task<Result<IReadOnlyList<WorkshopItem>, SteamError>>> Fetch { get; set; }
            = (_, _) => Task.FromResult(OkBatch());
        public Task<Result<IReadOnlyList<WorkshopItem>, SteamError>> GetMetadataAsync(IReadOnlyList<PublishedFileId> ids, CancellationToken ct = default)
        { Calls++; return Fetch(ids, ct); }
    }

    [Fact]
    public async Task Rest_And_CM_Whole_Batches_Start_In_Parallel_And_Cancellation_Does_Not_Commit_Late_Data()
    {
        var restStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cmStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var restResult = new TaskCompletionSource<Result<IReadOnlyList<WorkshopItem>, SteamError>>();
        var cmResult = new TaskCompletionSource<Result<IReadOnlyList<WorkshopItem>, SteamError>>();
        var api = new ControlledApi { Fetch = (ids, ct) => { Assert.Equal(2, ids.Count); restStarted.SetResult(true); return restResult.Task; } };
        var cm = new ControlledMetadata { Fetch = (ids, ct) => { Assert.Equal(2, ids.Count); cmStarted.SetResult(true); return cmResult.Task; } };
        var checker = new WorkshopUpdateChecker(api, secondary: cm);
        using var cancel = new CancellationTokenSource();
        var time = DateTime.UtcNow;
        var work = checker.CheckReportAsync(new[] { new InstalledModSnapshot(IdA, time.AddDays(-1), 1, 100, true),
            new InstalledModSnapshot(IdB, time.AddDays(-1), 1, 100, true) }, ct: cancel.Token);
        // A sequential implementation deadlocks here because neither result is released yet.
        await Task.WhenAll(restStarted.Task, cmStarted.Task).WaitAsync(TimeSpan.FromSeconds(2));
        Assert.False(work.IsCompleted);
        Assert.Equal(1, cm.Calls);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => work);
        restResult.SetResult(OkBatch(Item(IdA, time), Item(IdB, time)));
        cmResult.SetResult(OkBatch(Item(IdA, time), Item(IdB, time)));
        Assert.True(work.IsCanceled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task One_Failed_Source_Remains_Explicit_While_The_Independent_Source_Can_Supply_Real_Metadata(bool restFails)
    {
        var time = DateTime.UtcNow;
        var good = OkBatch(Item(IdA, time));
        var failed = Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(SteamError.Timeout);
        var api = new ControlledApi { Fetch = (_, _) => Task.FromResult(restFails ? failed : good) };
        var cm = new ControlledMetadata { Fetch = (_, _) => Task.FromResult(restFails ? good : failed) };
        var checker = new WorkshopUpdateChecker(api, secondary: cm);
        var result = await checker.CheckReportAsync(new[] { new InstalledModSnapshot(IdA, time.AddDays(-1), 1, 100, true) });
        Assert.True(result.IsOk);
        Assert.Single(result.Value!.Candidates);
        var degradation = Assert.Single(result.Value.SourceFailures!);
        Assert.Equal(restFails ? "REST" : "CM", degradation.Key);
        Assert.Equal(SteamError.Timeout, degradation.Value);
        Assert.Equal(1, cm.Calls);
    }
}
