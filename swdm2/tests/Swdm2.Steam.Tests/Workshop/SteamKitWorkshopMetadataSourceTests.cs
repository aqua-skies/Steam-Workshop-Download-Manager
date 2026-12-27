using SteamKit2;
using SteamKit2.Internal;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.Steam.Tests.Workshop;

public sealed class SteamKitWorkshopMetadataSourceTests
{
    private static readonly PublishedFileId Id = new(135509255);
    private static PublishedFileDetails Detail() => new()
    {
        result = (uint)EResult.OK, publishedfileid = Id.Value, consumer_appid = 4000,
        creator_appid = 99, time_updated = 1756156629, file_size = 7370049,
        hcontent_file = 3610345731342413136, title = "Public item", file_type = 0
    };

    private sealed class Session : IAnonymousWorkshopMetadataSession
    {
        public int Logins { get; private set; }
        public int Requests { get; private set; }
        public int Disposals { get; private set; }
        public IReadOnlyList<PublishedFileId>? Ids { get; private set; }
        public CancellationToken LastToken { get; private set; }
        public Func<CancellationToken, Task<EResult>> Login { get; set; } = _ => Task.FromResult(EResult.OK);
        public Func<CancellationToken, Task<(EResult, IReadOnlyList<PublishedFileDetails>)>> Details { get; set; }
            = _ => Task.FromResult<(EResult, IReadOnlyList<PublishedFileDetails>)>((EResult.OK, new[] { Detail() }));
        public Task<EResult> LogOnAnonymousAsync(CancellationToken ct)
        { Logins++; LastToken = ct; return Login(ct); }
        public Task<(EResult Result, IReadOnlyList<PublishedFileDetails> Details)> GetDetailsAsync(IReadOnlyList<PublishedFileId> ids, CancellationToken ct)
        { Requests++; Ids = ids; LastToken = ct; return Details(ct); }
        public ValueTask DisposeAsync() { Disposals++; return ValueTask.CompletedTask; }
    }

    [Fact]
    public async Task Whole_Batch_Uses_One_Anonymous_Login_And_One_Metadata_Request_Then_Disposes()
    {
        var session = new Session();
        var source = new SteamKitWorkshopMetadataSource(() => session, TimeSpan.FromSeconds(5));
        var ids = new[] { Id, new PublishedFileId(555) };
        var result = await source.GetMetadataAsync(ids);
        Assert.True(result.IsOk);
        Assert.Equal(ids, session.Ids);
        Assert.Equal(1, session.Logins);
        Assert.Equal(1, session.Requests);
        Assert.Equal(1, session.Disposals);
        var item = Assert.Single(result.Value!);
        Assert.Equal(new AppId(4000), item.AppId); // Consumer app, never creator upload tool.
        Assert.Equal(Id, item.Id);
        Assert.Equal((ulong)3610345731342413136, item.ContentHandle);
        Assert.Equal((ulong)7370049, item.FileSize);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1756156629).UtcDateTime, item.LastUpdatedUtc);
        Assert.Equal(DateTimeKind.Utc, item.LastUpdatedUtc!.Value.Kind);
    }

    [Fact]
    public void Optional_Protocol_Fields_Remain_Unknown_And_Failed_Or_Invalid_Identity_Is_Not_Success()
    {
        var minimal = new PublishedFileDetails { result = 1, publishedfileid = Id.Value, consumer_appid = 4000 };
        var item = SteamKitWorkshopMetadataSource.Map(minimal);
        Assert.NotNull(item);
        Assert.Null(item.FileSize);
        Assert.Null(item.ContentHandle);
        Assert.Null(item.LastUpdatedUtc);
        minimal.file_size = 0;
        Assert.Equal((ulong)0, SteamKitWorkshopMetadataSource.Map(minimal)!.FileSize); // Explicit zero is not absent.
        minimal.result = (uint)EResult.AccessDenied;
        Assert.Null(SteamKitWorkshopMetadataSource.Map(minimal));
        Assert.Null(SteamKitWorkshopMetadataSource.Map(new PublishedFileDetails
            { result = 1, publishedfileid = Id.Value, creator_appid = 4000 }));
    }

    [Theory]
    [InlineData("login")]
    [InlineData("request")]
    public async Task Deadline_Bounds_Every_Phase_Even_If_Transport_Ignores_Cancellation(string phase)
    {
        var session = new Session();
        if (phase == "login") session.Login = _ => new TaskCompletionSource<EResult>().Task;
        else session.Details = _ => new TaskCompletionSource<(EResult, IReadOnlyList<PublishedFileDetails>)>().Task;
        var source = new SteamKitWorkshopMetadataSource(() => session, TimeSpan.FromMilliseconds(30));
        var result = await source.GetMetadataAsync(new[] { Id, new PublishedFileId(555) }).WaitAsync(TimeSpan.FromSeconds(3));
        Assert.False(result.IsOk);
        Assert.Equal(SteamError.Timeout, result.Error);
        Assert.True(session.LastToken.IsCancellationRequested);
        Assert.Equal(1, session.Disposals);
        Assert.Equal(1, session.Logins);
        Assert.Equal(phase == "login" ? 0 : 1, session.Requests);
    }

    [Fact]
    public async Task Whole_Batch_Caller_Cancellation_Propagates_And_Disposes_Instead_Of_Returning_Empty_Success()
    {
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = new Session
        {
            Details = _ => { started.SetResult(true); return new TaskCompletionSource<(EResult, IReadOnlyList<PublishedFileDetails>)>().Task; }
        };
        var source = new SteamKitWorkshopMetadataSource(() => session, TimeSpan.FromSeconds(5));
        using var cancel = new CancellationTokenSource();
        var pending = source.GetMetadataAsync(new[] { Id, new PublishedFileId(555) }, cancel.Token);
        await started.Task;
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.True(session.LastToken.IsCancellationRequested);
        Assert.Equal(1, session.Disposals);
        Assert.Equal(1, session.Requests);
    }

    [Fact]
    public async Task Anonymous_Authentication_Failure_Has_No_Account_Or_Guard_Fallback()
    {
        var session = new Session { Login = _ => Task.FromResult(EResult.AccountLogonDenied) };
        var source = new SteamKitWorkshopMetadataSource(() => session, TimeSpan.FromSeconds(5));
        var result = await source.GetMetadataAsync(new[] { Id });
        Assert.False(result.IsOk);
        Assert.Equal(SteamError.AuthRequired, result.Error);
        Assert.Equal(1, session.Logins);
        Assert.Equal(0, session.Requests);
        Assert.Equal(1, session.Disposals);
    }

    [Fact]
    public async Task Empty_And_Precancelled_Batches_Do_Not_Create_A_Session()
    {
        var created = 0;
        var source = new SteamKitWorkshopMetadataSource(() => { created++; return new Session(); }, TimeSpan.FromSeconds(5));
        Assert.True((await source.GetMetadataAsync(Array.Empty<PublishedFileId>())).IsOk);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.GetMetadataAsync(new[] { Id }, cancel.Token));
        Assert.Equal(0, created);
    }
    [Fact]
    public async Task Production_Session_Disposal_Joins_Its_Private_Pump_Without_Connecting()
    {
        // Constructing the transient session starts only its local callback pump; LogOn is never invoked.
        var session = new AnonymousWorkshopMetadataSession();
        await session.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(session.IsPumpStopped);
    }
    [Theory]
    [InlineData("denied", SteamError.AuthRequired)]
    [InlineData("duplicate", SteamError.Deserialization)]
    [InlineData("empty", SteamError.NotFound)]
    public async Task Per_Item_Failure_Or_Ambiguous_Response_Is_Not_An_Empty_Success(string scenario, SteamError error)
    {
        var detail = Detail();
        if (scenario == "denied") detail.result = (uint)EResult.AccessDenied;
        IReadOnlyList<PublishedFileDetails> details = scenario == "empty" ? Array.Empty<PublishedFileDetails>()
            : scenario == "duplicate" ? new[] { detail, detail } : new[] { detail };
        var session = new Session { Details = _ => Task.FromResult((EResult.OK, details)) };
        var source = new SteamKitWorkshopMetadataSource(() => session, TimeSpan.FromSeconds(5));
        var result = await source.GetMetadataAsync(new[] { Id });
        Assert.False(result.IsOk);
        Assert.Equal(error, result.Error);
        Assert.Equal(1, session.Disposals);
    }
}
