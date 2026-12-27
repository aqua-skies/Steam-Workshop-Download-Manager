using SteamKit2;
using SteamKit2.Internal;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;

namespace Swdm2.Steam.Workshop;

/// <summary>One isolated anonymous CM session and one PublishedFile.GetDetails request per batch.
/// No user account, shared download callback pump, manifest resolution or file downloads.</summary>
public sealed class SteamKitWorkshopMetadataSource : IWorkshopMetadataSource
{
    private readonly TimeSpan _deadline;
    private readonly Func<IAnonymousWorkshopMetadataSession> _createSession;

    public SteamKitWorkshopMetadataSource(TimeSpan? deadline = null)
        : this(() => new AnonymousWorkshopMetadataSession(), deadline ?? TimeSpan.FromSeconds(30)) { }

    internal SteamKitWorkshopMetadataSource(Func<IAnonymousWorkshopMetadataSession> createSession, TimeSpan deadline)
    {
        ArgumentNullException.ThrowIfNull(createSession);
        if (deadline <= TimeSpan.Zero || deadline.TotalMilliseconds > uint.MaxValue - 1) throw new ArgumentOutOfRangeException(nameof(deadline));
        _createSession = createSession;
        _deadline = deadline;
    }

    public async Task<Result<IReadOnlyList<WorkshopItem>, SteamError>> GetMetadataAsync(
        IReadOnlyList<PublishedFileId> ids, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        ct.ThrowIfCancellationRequested();
        var requested = ids.Distinct().ToArray();
        if (requested.Length == 0) return Result<IReadOnlyList<WorkshopItem>, SteamError>.Ok(Array.Empty<WorkshopItem>());
        // Keep the API and CM request sizes aligned and bound a standalone caller as well.
        if (requested.Length > 100) return Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(SteamError.InvalidConfiguration);
        using var timeout = new CancellationTokenSource(_deadline);
        using var request = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        try
        {
            await using var session = _createSession();
            var login = await session.LogOnAnonymousAsync(request.Token).WaitAsync(request.Token).ConfigureAwait(false);
            if (login != EResult.OK) return Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(MapResult(login));
            var response = await session.GetDetailsAsync(requested, request.Token).WaitAsync(request.Token).ConfigureAwait(false);
            request.Token.ThrowIfCancellationRequested();
            if (response.Result != EResult.OK) return Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(MapResult(response.Result));
            foreach (var detail in response.Details.Where(detail => requested.Any(id => id.Value == detail.publishedfileid)))
            {
                if (!detail.ShouldSerializeresult())
                    return Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(SteamError.Deserialization);
                if (detail.result != (uint)EResult.OK)
                    return Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(MapResult((EResult)detail.result));
            }
            var items = response.Details.Select(Map).Where(item => item is not null && requested.Contains(item.Id))
                .Select(item => item!).ToArray();
            // Duplicated identities are ambiguous; never select an arbitrary content version.
            if (items.GroupBy(item => item.Id).Any(group => group.Count() > 1))
                return Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(SteamError.Deserialization);
            if (items.Length == 0) return Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(SteamError.NotFound);
            return Result<IReadOnlyList<WorkshopItem>, SteamError>.Ok(items);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && timeout.IsCancellationRequested)
        { return Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(SteamError.Timeout); }
        catch (OperationCanceledException) { throw; }
        catch (TimeoutException) { return Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(SteamError.Timeout); }
        catch (Exception ex) when (ex is IOException or System.Net.Sockets.SocketException or InvalidOperationException)
        { return Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(SteamError.Network); }
    }

    internal static WorkshopItem? Map(PublishedFileDetails detail)
    {
        // Optional protobuf scalars have zero defaults. Presence is significant, especially size=0.
        if (!detail.ShouldSerializeresult() || detail.result != (uint)EResult.OK
            || detail.publishedfileid == 0 || !detail.ShouldSerializeconsumer_appid()
            || detail.consumer_appid is 0 or > int.MaxValue) return null;
        DateTime? updated = detail.ShouldSerializetime_updated() && detail.time_updated > 0
            ? DateTimeOffset.FromUnixTimeSeconds(detail.time_updated).UtcDateTime : null;
        return new WorkshopItem(new PublishedFileId(detail.publishedfileid), new AppId((int)detail.consumer_appid), detail.title ?? string.Empty)
        {
            LastUpdatedUtc = updated,
            FileSize = detail.ShouldSerializefile_size() ? detail.file_size : null,
            ContentHandle = detail.ShouldSerializehcontent_file() && detail.hcontent_file > 0 ? detail.hcontent_file : null,
            IsCollection = detail.ShouldSerializefile_type() ? detail.file_type switch { 0 => false, 2 => true, _ => null } : null
        };
    }

    internal static SteamError MapResult(EResult result) => result switch
    {
        EResult.Timeout => SteamError.Timeout,
        EResult.RateLimitExceeded => SteamError.RateLimited,
        EResult.AccessDenied or EResult.AccountLogonDenied or EResult.AccountLoginDeniedNeedTwoFactor => SteamError.AuthRequired,
        EResult.FileNotFound => SteamError.NotFound,
        _ => SteamError.Network
    };
}

internal interface IAnonymousWorkshopMetadataSession : IAsyncDisposable
{
    Task<EResult> LogOnAnonymousAsync(CancellationToken ct);
    Task<(EResult Result, IReadOnlyList<PublishedFileDetails> Details)> GetDetailsAsync(IReadOnlyList<PublishedFileId> ids, CancellationToken ct);
}

internal sealed class AnonymousWorkshopMetadataSession : IAnonymousWorkshopMetadataSession
{
    private readonly SteamClient _client = new();
    private readonly CallbackManager _callbacks;
    private readonly SteamUser _user;
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource<bool> _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<EResult> _loggedOn = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<IDisposable> _subscriptions = new();
    private readonly Task _pump;
    internal bool IsPumpStopped => _pump.IsCompleted;

    internal AnonymousWorkshopMetadataSession()
    {
        _callbacks = new CallbackManager(_client);
        _user = _client.GetHandler<SteamUser>()!;
        _subscriptions.Add(_callbacks.Subscribe<SteamClient.ConnectedCallback>(_ => _connected.TrySetResult(true)));
        _subscriptions.Add(_callbacks.Subscribe<SteamUser.LoggedOnCallback>(callback => _loggedOn.TrySetResult(callback.Result)));
        _subscriptions.Add(_callbacks.Subscribe<SteamClient.DisconnectedCallback>(_ =>
        {
            _connected.TrySetException(new IOException("Anonymous metadata session disconnected."));
            _loggedOn.TrySetResult(EResult.NoConnection);
        }));
        // Dedicated to this transient client, and stopped/joined by DisposeAsync on every outcome.
        _pump = Task.Run(() =>
        {
            try
            {
                while (!_stop.IsCancellationRequested) _callbacks.RunWaitCallbacks(TimeSpan.FromMilliseconds(100));
            }
            catch (Exception error)
            {
                _connected.TrySetException(error);
                _loggedOn.TrySetException(error);
            }
        });
    }

    public async Task<EResult> LogOnAnonymousAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _client.Connect();
        await _connected.Task.WaitAsync(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        _user.LogOnAnonymous(); // No LogOnDetails, credentials or Guard retry path exists here.
        return await _loggedOn.Task.WaitAsync(ct).ConfigureAwait(false);
    }

    public async Task<(EResult Result, IReadOnlyList<PublishedFileDetails> Details)> GetDetailsAsync(
        IReadOnlyList<PublishedFileId> ids, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var request = new CPublishedFile_GetDetails_Request();
        foreach (var id in ids) request.publishedfileids.Add(new PublishedFileID(id.Value));
        var service = _client.GetHandler<SteamUnifiedMessages>()!.CreateService<PublishedFile>();
        var job = service.GetDetails(request);
        job.Timeout = TimeSpan.FromSeconds(30);
        var response = await job.ToTask().WaitAsync(ct).ConfigureAwait(false);
        return (response.Result, response.Body.publishedfiledetails.ToArray());
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        try { _client.Disconnect(); }
        finally
        {
            try { await _pump.ConfigureAwait(false); }
            finally
            {
                foreach (var subscription in _subscriptions) subscription.Dispose();
                _stop.Dispose();
            }
        }
    }
}
