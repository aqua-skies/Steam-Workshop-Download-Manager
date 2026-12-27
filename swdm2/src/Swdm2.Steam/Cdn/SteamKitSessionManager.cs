using SteamKit2;
using Swdm2.Core.Results;

namespace Swdm2.Steam.Cdn;

/// <summary>
/// SteamKit2 会话管理默认实现（D4.1):
/// - SteamClient+CallbackManager 连接 CM（SteamKit 内置服务器列表）→ SteamUser.LogOn;
/// - Steam Guard（邮件码/2FA):EResult.AccountLogonDenied 等 → <see cref="ISteamGuardPrompter"/> 收码 → 带 GuardCode 重试（上限 2 次=防刷码）;
/// - EResult → SteamError 映射（401 语义=InvalidPassword/InvalidLoginAuthCode/AccountLogonDenied→AuthRequired);
/// - 测试 seam:<see cref="LogOnFunc"/> 注入假登录结果（生产=SteamKit 真链，同 qa-20 D3.3 进程 seam 模式）;
/// - ⚠️[参数待重标定] CM 连接超时 30s(C7/D2.6 方法学：1.x 无同栈经验值）。
/// </summary>
public sealed class SteamKitSessionManager : ISteamSessionManager
{
    /// <summary>⚠️[参数待重标定] CM 连接+登录总超时（秒）。</summary>
    public const int DefaultTimeoutSeconds = 30;

    /// <summary>⚠️[参数待重标定] Steam Guard 收码重试上限（防刷码；含邮箱码错误+2FA 码错误）。</summary>
    public const int MaxGuardRetries = 2;

    private readonly ISteamGuardPrompter? _prompter;
    private readonly int _timeoutSeconds;

    /// <summary>
    /// 测试 seam：假登录结果（生产=SteamKit 真链）。
    /// 签式（login, ct) → (EResult, SteamId)。null=用真链。
    /// </summary>
    internal Func<SteamSessionLogin, CancellationToken, Task<(EResult Result, ulong SteamId)>>? LogOnFunc { get; set; }

    public SteamSession? Current { get; private set; }

    // Preserve only the protocol result for diagnostics; never retain credentials or Guard codes.
    internal EResult? LastLogOnResult { get; private set; }

    // Opt-in safe metadata only. Diagnostics must never receive login values.
    internal Action<string>? LoginDiagnostic { get; set; }

    public SteamKitSessionManager(ISteamGuardPrompter? prompter = null, int? timeoutSeconds = null)
    {
        _prompter = prompter;
        _timeoutSeconds = timeoutSeconds ?? DefaultTimeoutSeconds;
    }

    /// <summary>
    /// 测试/诊断注入 seam（生产=SteamKit 真链，null 不覆盖）。
    /// App 环境容忍门触发（SWDM2_TEST_2FA=1)注入桩=假 CM 拒认证→走 2FA 弹窗链路（#23 场景）。
    /// </summary>
    /// <param name="prompter">收码回调（App 弹窗 A11)。</param>
    /// <param name="logOnOverride">登录结果桩（login,ct)→(EResult,SteamId);null=SteamKit 真链。</param>
    /// <param name="timeoutSeconds">超时秒。</param>
    public SteamKitSessionManager(
        ISteamGuardPrompter? prompter,
        Func<SteamSessionLogin, CancellationToken, Task<(EResult Result, ulong SteamId)>>? logOnOverride,
        int? timeoutSeconds = null)
        : this(prompter, timeoutSeconds)
    {
        LogOnFunc = logOnOverride;
    }

    public async Task<Result<SteamSession, SteamError>> LoginAsync(SteamSessionLogin login, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(login);
        var attempt = login;
        var guardTries = 0;

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var outcome = await (LogOnFunc ?? RealLogOnAsync)(attempt, ct).ConfigureAwait(false);
            LastLogOnResult = outcome.Result;

            if (outcome.Result == EResult.OK)
            {
                Current = new SteamSession(
                    Account: attempt.IsAnonymous ? "anonymous" : attempt.Username!,
                    IsAnonymous: attempt.IsAnonymous,
                    SteamId: outcome.SteamId,
                    LoggedInAtUtc: DateTimeOffset.UtcNow);
                return Result<SteamSession, SteamError>.Ok(Current);
            }

            // Steam Guard：邮箱码被拒/未提供 → 回调收码重试
            if (NeedsGuardCode(outcome.Result) && _prompter is not null && guardTries < MaxGuardRetries)
            {
                guardTries++;
                var code = await _prompter.PromptGuardCodeAsync(attempt.Username ?? "anonymous", ct).ConfigureAwait(false);
                if (string.IsNullOrEmpty(code))
                    return Result<SteamSession, SteamError>.Fail(SteamError.AuthRequired); // 用户取消收码=拒认证
                attempt = attempt with { GuardCode = code };
                continue;
            }

            return Result<SteamSession, SteamError>.Fail(MapLogOnResult(outcome.Result));
        }
    }

    /// <summary>需要 Steam Guard 码的 EResult 集合（邮箱码+2FA)。</summary>
    internal static bool NeedsGuardCode(EResult result)
        => result == EResult.AccountLogonDenied
           || result == EResult.InvalidLoginAuthCode
           || result == EResult.TwoFactorCodeMismatch
           || result == EResult.AccountLoginDeniedNeedTwoFactor;

    /// <summary>EResult → SteamError 映射（401=拒凭证→AuthRequired;HTTP 401 同语义）。</summary>
    internal static SteamError MapLogOnResult(EResult result)
        => result switch
        {
            EResult.InvalidPassword => SteamError.AuthRequired,            // 401 语义
            EResult.InvalidLoginAuthCode => SteamError.AuthRequired,       // 2FA 码错
            EResult.AccountLogonDenied => SteamError.AuthRequired,         // 需邮箱 Steam Guard
            EResult.AccountLoginDeniedNeedTwoFactor => SteamError.AuthRequired,
            EResult.AccountDisabled => SteamError.AuthRequired,
            EResult.RateLimitExceeded => SteamError.RateLimited,
            EResult.ServiceUnavailable => SteamError.Network,
            EResult.Timeout => SteamError.Timeout,
            EResult.Banned => SteamError.Blocked,
            _ => SteamError.Network
        };

    /// <summary>生产真链：SteamClient 连 CM + SteamUser.LogOn（阻塞至 LoggedOn/超时）。</summary>
    private async Task<(EResult Result, ulong SteamId)> RealLogOnAsync(SteamSessionLogin login, CancellationToken ct)
    {
        var client = new SteamClient();
        var manager = new CallbackManager(client);
        var user = client.GetHandler<SteamUser>()!;

        var outcome = await RunLoginCallbacksAsync(events => new LoginSubscriptions(
                manager.Subscribe<SteamClient.ConnectedCallback>(_ => events.Connected()),
                manager.Subscribe<SteamClient.DisconnectedCallback>(cb => events.Disconnected(cb.UserInitiated)),
                manager.Subscribe<SteamUser.LoggedOnCallback>(cb => events.LoggedOn(
                    (cb.Result, cb.ClientSteamID is null ? 0UL : (ulong)cb.ClientSteamID)))),
            () => manager.RunWaitCallbacks(TimeSpan.FromMilliseconds(200)),
            () => client.Connect(), () => SubmitLogOn(login, () => user.LogOnAnonymous(), details => user.LogOn(details)),
            () => client.Disconnect(), TimeSpan.FromSeconds(_timeoutSeconds), ct, LoginDiagnostic).ConfigureAwait(false);
        if (outcome.Result == EResult.OK)
        {
            // Subsequent CDN operations own their callback pump; the login pump has already ended.
            LiveClient = client;
            LiveManager = manager;
        }
        return outcome;
    }

    internal sealed record LoginEvents(Action Connected, Action<bool> Disconnected,
        Action<(EResult Result, ulong SteamId)> LoggedOn);

    internal sealed class LoginSubscriptions(params IDisposable[] subscriptions) : IDisposable
    {
        public void Dispose()
        {
            foreach (var subscription in subscriptions) subscription.Dispose();
        }
    }

    // Compatibility seam for controlled task-based callback tests.
    internal static Task<(EResult Result, ulong SteamId)> RunLoginCallbacksAsync(
        Task connected, Task<(EResult Result, ulong SteamId)> loggedOn,
        Action runCallbacks, Action connect, Action submitLogOn, Action disconnect,
        TimeSpan timeout, CancellationToken ct)
    {
        LoginEvents? events = null;
        var sentConnected = false;
        var sentLoggedOn = false;
        return RunLoginCallbacksAsync(e => { events = e; return new LoginSubscriptions(); }, () =>
        {
            runCallbacks();
            if (!sentConnected && connected.IsCompleted)
            {
                connected.GetAwaiter().GetResult();
                sentConnected = true;
                events!.Connected();
            }
            if (!sentLoggedOn && loggedOn.IsCompleted)
            {
                var outcome = loggedOn.GetAwaiter().GetResult();
                sentLoggedOn = true;
                events!.LoggedOn(outcome);
            }
        }, connect, submitLogOn, disconnect, timeout, ct);
    }

    internal static async Task<(EResult Result, ulong SteamId)> RunLoginCallbacksAsync(
        Func<LoginEvents, IDisposable> subscribe, Action runCallbacks, Action connect,
        Action submitLogOn, Action disconnect, TimeSpan timeout, CancellationToken ct,
        Action<string>? diagnostic = null)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var gate = new object();
        var completion = new TaskCompletionSource<(EResult Result, ulong SteamId)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = false;
        var wasConnected = false;
        var attempts = 0;
        var retainConnection = false;
        var phase = "connecting";
        void Trace(string stage, EResult? result = null, bool? userInitiated = null)
        {
            if (diagnostic is null) return;
            try
            {
                // Every field is fixed protocol metadata; never interpolate login,
                // SteamID, endpoint, exception text, or server-supplied strings.
                diagnostic($"stage={stage};phase={phase};attempt={attempts};elapsedMs={clock.ElapsedMilliseconds};result={result};userInitiated={userInitiated}");
            }
            catch { /* A diagnostic sink cannot change the protocol outcome. */ }
        }
        bool CanAct()
        {
            if (stopped || completion.Task.IsCompleted || ct.IsCancellationRequested) return false;
            if (clock.Elapsed < timeout) return true;
            completion.TrySetResult((EResult.Timeout, 0));
            Trace("deadline", EResult.Timeout);
            return false;
        }
        void ConnectNext()
        {
            if (!CanAct()) return;
            attempts++;
            Trace("connect-start");
            connect();
            Trace("connect-return");
        }
        using var subscriptions = subscribe(new LoginEvents(
            () =>
            {
                lock (gate)
                {
                    if (!CanAct() || wasConnected) return;
                    wasConnected = true;
                    Trace("connected");
                    phase = "logon";
                    Trace("logon-submit");
                    submitLogOn(); // Exactly once, even if duplicate Connected callbacks arrive.
                    Trace("logon-submitted");
                }
            },
            userInitiated =>
            {
                lock (gate)
                {
                    if (!CanAct()) return;
                    Trace("disconnected", userInitiated: userInitiated);
                    if (!wasConnected && !userInitiated && attempts < 3) ConnectNext();
                    else completion.TrySetResult((EResult.NoConnection, 0));
                }
            },
            outcome =>
            {
                lock (gate)
                {
                    if (CanAct() && wasConnected)
                    {
                        Trace("logged-on", outcome.Result);
                        completion.TrySetResult(outcome);
                    }
                }
            }));
        Task pump = Task.CompletedTask;
        try
        {
            ct.ThrowIfCancellationRequested();
            lock (gate) ConnectNext();
            pump = Task.Run(() =>
            {
                while (!lifetime.IsCancellationRequested) runCallbacks();
            });
            var remaining = timeout - clock.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                Trace("deadline", EResult.Timeout);
                return (EResult.Timeout, 0);
            }
            var waiting = completion.Task.WaitAsync(remaining, lifetime.Token);
            var first = await Task.WhenAny(waiting, pump).ConfigureAwait(false);
            if (first == pump)
            {
                await pump.ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                throw new InvalidOperationException("Login callback pump ended before the protocol stage completed.");
            }
            (EResult Result, ulong SteamId) outcome;
            try { outcome = await waiting.ConfigureAwait(false); }
            catch (TimeoutException)
            {
                Trace("deadline", EResult.Timeout);
                return (EResult.Timeout, 0);
            }
            ct.ThrowIfCancellationRequested();
            retainConnection = outcome.Result == EResult.OK;
            Trace("complete", outcome.Result);
            return outcome;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            Trace("cancelled");
            throw;
        }
        finally
        {
            // Fence all callback actions before disconnecting. An already-running callback
            // must leave this gate first; later callbacks cannot reconnect or submit logon.
            lock (gate) stopped = true;
            lifetime.Cancel();
            Trace("cleanup-start");
            try
            {
                if (!retainConnection)
                {
                    Trace("disconnect-start");
                    disconnect();
                    Trace("disconnect-return");
                }
            }
            finally
            {
                try { await pump.ConfigureAwait(false); }
                catch
                {
                    Trace("pump-fault");
                    if (retainConnection) disconnect();
                    throw;
                }
                finally { Trace("pump-stopped"); }
                // The using subscription scope detaches login callbacks after the pump stops,
                // including success: CDN operations subsequently own this callback manager.
            }
        }
    }

    // Keep the protocol dispatch testable without connecting to CM or authenticating an account.
    internal static void SubmitLogOn(SteamSessionLogin login, Action anonymousLogOn,
        Action<SteamUser.LogOnDetails> accountLogOn)
    {
        if (login.IsAnonymous)
        {
            anonymousLogOn();
            return;
        }

        accountLogOn(new SteamUser.LogOnDetails
        {
            Username = login.Username,
            Password = login.Password,
            AuthCode = login.GuardCode,
            TwoFactorCode = login.GuardCode,
        });
    }

    /// <summary>已连接的 Live 客户端（D4.2+ CDN 原语消费；未登录=null)。</summary>
    internal SteamClient? LiveClient { get; private set; }

    /// <summary>Live 回调管理器（同上；SteamKitCdnClient.CallbackPump 驱动）。</summary>
    internal CallbackManager? LiveManager { get; private set; }

    /// <summary>登出/断线（释放会话；AppHost.StopAsync 消费）。</summary>
    public void Disconnect()
    {
        LiveClient?.Disconnect();
        LiveClient = null;
        LiveManager = null;
    }
}
