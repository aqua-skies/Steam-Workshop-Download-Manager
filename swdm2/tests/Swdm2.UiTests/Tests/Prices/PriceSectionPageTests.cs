using Swdm2.App.Ui.Pages;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Prices;
using Xunit;

namespace Swdm2.UiTests.Tests.Prices;

public sealed class PriceSectionPageTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static PriceBundle Itad(decimal amount = 42) => new(new PriceSnapshot(PriceSource.Itad, Now, true)
    { Current = new Money(amount, "USD"), Change = PriceChange.Decreased },
    new ItadPriceContext { ShopName = "Steam", Url = new Uri("https://store.steampowered.com/app/570/"), CurrencyFallback = true, EffectiveCountry = "US", EffectiveCurrency = "USD" });
    private static PriceSectionPageViewModel Vm(IPriceChannelRouter router) => new(new AppId(570), router, "Dota 2");
    private sealed class Router(Func<CancellationToken, Task<Result<PriceBundle, PriceError>>> run) : IPriceChannelRouter
    {
        public AppId? RequestedId;
        public string? RequestedTitle;
        public Task<Result<PriceBundle, PriceError>> GetSnapshotAsync(AppId appId, string? title, CancellationToken ct = default)
        { RequestedId = appId; RequestedTitle = title; return run(ct); }
    }
    private static Router Returns(PriceBundle bundle) => new(_ => Task.FromResult(Result<PriceBundle, PriceError>.Ok(bundle)));

    [WpfFact]
    public async Task Regular_And_Official_Badges_Follow_Verified_Context_And_Clear_On_Missing_Data()
    {
        var bundle = Itad(); var vm = Vm(Returns(bundle));
        var changes = new List<string?>(); vm.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        foreach (var (flag, label) in new[] { ("H", "历史最低价"), ("N", "新历史最低价"), ("S", "该商店最低价"), ("future", "未知标记") })
        {
            vm.SetRouter(Returns(bundle with { ItadContext = bundle.ItadContext! with { RegularPrice = new Money(75.25m, "EUR"), DealFlag = flag } }));
            await vm.RefreshAsync();
            Assert.Equal("75.25 EUR", vm.RegularPrice); Assert.True(vm.HasRegularPrice); Assert.Contains(label, vm.DealBadge);
        }
        Assert.Contains(nameof(vm.RegularPrice), changes); Assert.Contains(nameof(vm.HasRegularPrice), changes); Assert.Contains(nameof(vm.DealBadge), changes);
        vm.SetRouter(Returns(bundle)); await vm.RefreshAsync();
        Assert.False(vm.HasRegularPrice); Assert.Equal("未知", vm.RegularPrice); Assert.Equal("API 未提供标记", vm.DealBadge);
        vm.SetRouter(Returns(bundle with { Snapshot = new PriceSnapshot(PriceSource.LLM, Now, false), ItadContext = bundle.ItadContext! with { RegularPrice = new Money(99, "USD"), DealFlag = "N" } }));
        await vm.RefreshAsync();
        Assert.False(vm.HasRegularPrice); Assert.Equal("API 未提供标记", vm.DealBadge);
    }

    [WpfFact]
    public void Attribution_And_Key_Registration_Use_Official_Https_Links_And_Styled_Controls()
    {
        Assert.Equal("https://isthereanydeal.com/", PriceSectionPageViewModel.AttributionUrl.AbsoluteUri);
        Assert.Equal("https://isthereanydeal.com/apps/my/", Swdm2.App.Ui.Controls.PriceChannelSettings.RegistrationUrl.AbsoluteUri);
        var page = new PriceSectionPage(new AppId(570), Returns(Itad()));
        var settings = new Swdm2.App.Ui.Controls.PriceChannelSettings();
        var attribution = Assert.IsType<System.Windows.Controls.Button>(page.FindName("AttributionButton"));
        var registration = Assert.IsType<System.Windows.Controls.Button>(settings.FindName("RegistrationButton"));
        Assert.Equal("PriceSectionPage_Attribution", System.Windows.Automation.AutomationProperties.GetAutomationId(attribution));
        Assert.Equal("PriceSettings_RegisterItad", System.Windows.Automation.AutomationProperties.GetAutomationId(registration));
        Assert.Contains("IsThereAnyDeal", attribution.Content.ToString());
        Assert.Contains("ITAD API", registration.Content.ToString());
    }

    [WpfFact]
    public async Task Currency_Preference_Mismatch_States_Requested_And_Actual_Region_Without_Changing_Money()
    {
        var bundle = Itad();
        var vm = Vm(Returns(bundle with { ItadContext = bundle.ItadContext! with
        {
            RequestedCountry = "JP", PreferredCurrency = "JPY", EffectiveCountry = "JP", CurrencyFallback = false
        } }));
        await vm.RefreshAsync();
        Assert.Equal("42 USD", vm.CurrentPrice);
        Assert.Contains("请求区服：JP", vm.Currency); Assert.Contains("实际区服：JP", vm.Currency);
        Assert.Contains("偏好币种：JPY", vm.Currency); Assert.Contains("与偏好币种不同，未换算", vm.Currency);
        Assert.DoesNotContain("已回退", vm.Currency);
    }

    [WpfFact]
    public async Task Itad_Prices_Keep_Actual_Currency_Source_Time_Shop_And_Game_Context()
    {
        var router = Returns(Itad()); var vm = Vm(router);
        await vm.RefreshAsync();
        Assert.Equal("42 USD", vm.CurrentPrice); Assert.Equal("未知", vm.HistoricalLow);
        Assert.Contains("USD", vm.Currency); Assert.Contains("US", vm.Currency);
        Assert.Contains("IsThereAnyDeal", vm.Source); Assert.Contains("UTC", vm.UpdatedAt);
        Assert.Equal("Steam", vm.Shop); Assert.True(vm.HasStoreUrl); Assert.Contains("↓", vm.Change);
        Assert.Equal(new AppId(570), router.RequestedId); Assert.Equal("Dota 2", router.RequestedTitle);
    }
    [WpfFact]
    public async Task Ai_Supplement_Never_Fills_Missing_Verified_Field()
    {
        var candidate = new LlmPriceCandidate(new PriceSnapshot(PriceSource.LLM, Now, false)
        { Current = new Money(1, "CNY"), HistoricalLow = new Money(2, "CNY"), ModelName = "test-model" }, LlmConfidence.High,
        new[] { "https://example.com/evidence", "file:///secret", "javascript:alert(1)" }, "2025");
        var vm = Vm(Returns(Itad() with { LlmSupplement = candidate, LlmSupplemented = true }));
        await vm.RefreshAsync();
        Assert.Equal("42 USD", vm.CurrentPrice); Assert.Equal("未知", vm.HistoricalLow);
        Assert.True(vm.HasCandidate); Assert.Contains("待核验", vm.CandidateTitle);
        Assert.Contains("约", vm.CandidatePrices); Assert.Contains("非价格生效时间", vm.CandidateMetadata);
        Assert.Single(vm.CandidateLinks); Assert.Equal("https", vm.CandidateLinks[0].Url.Scheme);
    }
    [WpfFact]
    public async Task Llm_Only_Snapshot_Is_Always_An_Unverified_Separate_Reference()
    {
        var vm = Vm(Returns(new PriceBundle(new PriceSnapshot(PriceSource.LLM, Now, true)
        { Current = new Money(99, "USD"), ModelName = "model" }, null)));
        await vm.RefreshAsync();
        Assert.Equal("未知", vm.CurrentPrice); Assert.True(vm.HasCandidate);
        Assert.Contains("待核验", vm.CandidateTitle); Assert.Contains("99 USD", vm.CandidatePrices);
        Assert.Contains("未提供", vm.CandidateMetadata); Assert.DoesNotContain("实证报价", vm.Source);
    }
    [WpfFact]
    public async Task Missing_Key_Is_Actionable_And_Empty_Is_Not_Zero()
    {
        var vm = Vm(new Router(_ => Task.FromResult(Result<PriceBundle, PriceError>.Fail(PriceError.KeyNotConfigured))));
        await vm.RefreshAsync(); Assert.Contains("未配置", vm.Status); Assert.Contains("设置", vm.Status); Assert.Equal("未知", vm.CurrentPrice);
        vm.SetRouter(Returns(new PriceBundle(new PriceSnapshot(PriceSource.Itad, Now, true), null)));
        await vm.RefreshAsync(); Assert.Contains("暂无", vm.Status); Assert.Equal("未知", vm.CurrentPrice);
    }
    private sealed class DetailedRouter(PriceFailureDetails failure) : IPriceChannelRouter, IPriceFailureDetailsRouter
    {
        public int Calls;
        public Task<Result<PriceBundle, PriceError>> GetSnapshotAsync(AppId appId, string? title, CancellationToken ct = default)
            => throw new InvalidOperationException("The UI must use a single detailed request.");
        public Task<PriceQueryResult> GetSnapshotWithDetailsAsync(AppId appId, string? title, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(new PriceQueryResult(Result<PriceBundle, PriceError>.Fail(PriceError.BothFailed), failure));
        }
    }

    [WpfFact]
    public async Task Both_Failed_Shows_Authorization_Uncertainty_And_Unconfigured_Ai_Without_Losing_Quote()
    {
        var vm = Vm(Returns(Itad())); await vm.RefreshAsync();
        var router = new DetailedRouter(new PriceFailureDetails(PriceError.KeyNotConfigured, PriceError.LlmNotConfigured, true));
        vm.SetRouter(router); await vm.RefreshAsync();
        Assert.Contains("ITAD：请求未获授权", vm.Status);
        Assert.Contains("权限", vm.Status); Assert.Contains("尚不能确定原因", vm.Status);
        Assert.Contains("AI：渠道未配置", vm.Status); Assert.Contains("设置", vm.Status);
        Assert.DoesNotContain("密钥无效", vm.Status); Assert.DoesNotContain("密钥未配置", vm.Status);
        Assert.Equal("42 USD", vm.CurrentPrice); Assert.Equal(1, router.Calls);
    }

    [WpfFact]
    public async Task Both_Failed_Shows_Offline_And_Timeout_Reasons_And_Missing_Key_Is_Distinct()
    {
        var vm = Vm(new DetailedRouter(new PriceFailureDetails(PriceError.Network, PriceError.Timeout, true)));
        await vm.RefreshAsync();
        Assert.Contains("ITAD：网络或服务异常", vm.Status); Assert.Contains("AI：请求超时", vm.Status);
        Assert.Equal("未知", vm.CurrentPrice); Assert.False(vm.HasCandidate);
        vm.SetRouter(new DetailedRouter(new PriceFailureDetails(PriceError.KeyNotConfigured, PriceError.LlmNotConfigured, false)));
        await vm.RefreshAsync();
        Assert.Contains("ITAD：密钥未配置", vm.Status); Assert.DoesNotContain("请求未获授权", vm.Status);
    }

    [WpfFact]
    public async Task Refresh_Preserves_Previous_Quote_And_Rejects_Late_Old_Result()
    {
        var old = new TaskCompletionSource<Result<PriceBundle, PriceError>>();
        var latest = new TaskCompletionSource<Result<PriceBundle, PriceError>>();
        var vm = Vm(Returns(Itad(10))); await vm.RefreshAsync();
        vm.SetRouter(new Router(_ => old.Task)); var oldRun = vm.RefreshAsync();
        Assert.True(vm.IsLoading); Assert.Equal("10 USD", vm.CurrentPrice);
        vm.SetRouter(new Router(_ => latest.Task)); var newRun = vm.RefreshAsync();
        latest.SetResult(Result<PriceBundle, PriceError>.Ok(Itad(20))); await newRun;
        old.SetResult(Result<PriceBundle, PriceError>.Ok(Itad(999))); await oldRun;
        Assert.Equal("20 USD", vm.CurrentPrice); Assert.False(vm.IsLoading);
    }
    [WpfFact]
    public async Task Cancel_Stops_Loading_And_Ignores_Noncooperative_Result()
    {
        var pending = new TaskCompletionSource<Result<PriceBundle, PriceError>>();
        var vm = Vm(new Router(_ => pending.Task)); var run = vm.RefreshAsync();
        vm.CancelInFlight(); Assert.False(vm.IsLoading); Assert.Contains("取消", vm.Status);
        // Cancellation must finish the VM task before an uncooperative channel finishes.
        await run.WaitAsync(TimeSpan.FromSeconds(2));
        pending.SetResult(Result<PriceBundle, PriceError>.Ok(Itad()));
        Assert.Equal("未知", vm.CurrentPrice);
    }
    [WpfFact]
    public async Task Total_Deadline_Ends_Noncooperative_Wait_Preserves_Quote_And_Rejects_Late_Result()
    {
        var pending = new TaskCompletionSource<Result<PriceBundle, PriceError>>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken captured = default;
        var vm = new PriceSectionPageViewModel(new AppId(570), Returns(Itad(10)), "Dota 2", TimeSpan.FromMilliseconds(40));
        await vm.RefreshAsync();
        vm.SetRouter(new Router(token => { captured = token; return pending.Task; }));
        await vm.RefreshAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(captured.IsCancellationRequested);
        Assert.False(vm.IsLoading); Assert.Contains("超时", vm.Status); Assert.DoesNotContain("已取消", vm.Status);
        Assert.Equal("10 USD", vm.CurrentPrice);
        vm.CancelInFlight(); // Completed requests must no longer leave a disposed CTS reachable.
        vm.SetRouter(Returns(Itad(20))); await vm.RefreshAsync();
        pending.SetResult(Result<PriceBundle, PriceError>.Ok(Itad(999)));
        await Task.Yield();
        Assert.Equal("20 USD", vm.CurrentPrice); Assert.Equal("价格已更新", vm.Status); Assert.False(vm.IsLoading);
    }
    [WpfFact]
    public async Task Caller_Cancellation_Ends_Noncooperative_Wait_And_Is_Not_Reported_As_Timeout()
    {
        var pending = new TaskCompletionSource<Result<PriceBundle, PriceError>>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var caller = new CancellationTokenSource();
        CancellationToken captured = default;
        var vm = new PriceSectionPageViewModel(new AppId(570), new Router(token => { captured = token; return pending.Task; }),
            requestTimeout: TimeSpan.FromSeconds(5));
        var run = vm.RefreshAsync(caller.Token);
        caller.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(captured.IsCancellationRequested); Assert.False(vm.IsLoading);
        Assert.Contains("取消", vm.Status); Assert.DoesNotContain("超时", vm.Status);
        vm.CancelInFlight();
        pending.SetResult(Result<PriceBundle, PriceError>.Ok(Itad(999)));
        await Task.Yield();
        Assert.Equal("未知", vm.CurrentPrice); Assert.Contains("取消", vm.Status);
    }
    [WpfFact]
    public async Task Deadline_Cancels_Cooperative_Body_Read_And_Allows_A_Fresh_Request()
    {
        var bodyCancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var router = new Router(async token =>
        {
            try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
            catch (OperationCanceledException) { bodyCancelled.TrySetResult(true); throw; }
            return Result<PriceBundle, PriceError>.Ok(Itad(999));
        });
        var vm = new PriceSectionPageViewModel(new AppId(570), router, requestTimeout: TimeSpan.FromMilliseconds(40));
        await vm.RefreshAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(await bodyCancelled.Task.WaitAsync(TimeSpan.FromSeconds(2)));
        Assert.Contains("超时", vm.Status); Assert.False(vm.IsLoading);
        vm.SetRouter(Returns(Itad(20))); await vm.RefreshAsync();
        Assert.Equal("20 USD", vm.CurrentPrice); Assert.Equal("价格已更新", vm.Status);
    }
    [WpfFact]
    public async Task Old_Quote_Is_Dimmed_And_Network_Error_Preserves_Visible_Evidence()
    {
        var oldBundle = Itad() with { Snapshot = Itad().Snapshot with { FetchedAt = Now.AddDays(-2) } };
        var vm = Vm(Returns(oldBundle)); await vm.RefreshAsync();
        Assert.True(vm.IsStale); Assert.True(vm.QuoteOpacity < 1);
        vm.SetRouter(new Router(_ => throw new InvalidOperationException("network")));
        await vm.RefreshAsync(); Assert.Contains("失败", vm.Status); Assert.Equal("42 USD", vm.CurrentPrice); Assert.False(vm.IsLoading);
    }
    [WpfFact]
    public async Task Low_Confidence_And_Expired_Ai_Are_Visually_Subordinate_And_Never_Verified()
    {
        var candidate = new LlmPriceCandidate(new PriceSnapshot(PriceSource.LLM, Now.AddDays(-2), false)
        { Current = new Money(5, "USD") }, LlmConfidence.Low, Array.Empty<string>(), null);
        var vm = Vm(Returns(Itad() with { LlmSupplement = candidate }));
        await vm.RefreshAsync();
        Assert.True(vm.CandidateIsLow); Assert.True(vm.CandidateOpacity < 1);
        Assert.Contains("24", vm.CandidateFreshness); Assert.Contains("待核验", vm.CandidateTitle);
        Assert.Equal("42 USD", vm.CurrentPrice);
    }
    [WpfFact]
    public async Task Discount_Comes_Only_From_Verified_Itad_Context_And_Is_Not_Invented()
    {
        var bundle = Itad();
        var vm = Vm(Returns(bundle with { ItadContext = bundle.ItadContext! with { CutPercent = 25 } }));
        await vm.RefreshAsync(); Assert.Contains("25%", vm.Discount);
        vm.SetRouter(Returns(bundle with { ItadContext = bundle.ItadContext! with { CutPercent = null } }));
        await vm.RefreshAsync(); Assert.Equal("折扣未知", vm.Discount);
    }
    [WpfFact]
    public void Page_Requires_Game_And_Offers_Injected_Router_Without_Loading_Production_Configuration()
    {
        var page = new PriceSectionPage(new AppId(570), Returns(Itad()), "Dota 2");
        Assert.Equal(new AppId(570), page.GameId); Assert.NotNull(page.ViewModel);
        Assert.Throws<ArgumentNullException>(() => new PriceSectionPage(null!));
    }

    [WpfFact]
    public async Task Itad_Source_Time_And_Unknown_Quote_Time_Are_Not_Mislabeled_As_Fetch_Time()
    {
        var bundle = Itad();
        var vm = Vm(Returns(bundle with
        {
            ItadContext = bundle.ItadContext! with { CurrentAsOf = Now.AddHours(-3) }
        }));
        await vm.RefreshAsync();
        Assert.StartsWith("报价记录于 ", vm.UpdatedAt);
        Assert.DoesNotContain("抓取", vm.UpdatedAt);
        vm.SetRouter(Returns(bundle));
        await vm.RefreshAsync();
        Assert.StartsWith("抓取于 ", vm.UpdatedAt);
        Assert.Contains("报价时点未知", vm.UpdatedAt);
    }

    [WpfFact]
    public async Task Freshness_Notification_Crosses_24Hour_Boundary_Without_A_Channel_Request()
    {
        var now = Now.AddHours(24);
        var requests = 0;
        var candidate = new LlmPriceCandidate(new PriceSnapshot(PriceSource.LLM, Now, false)
            { Current = new Money(5, "USD") }, LlmConfidence.Low, Array.Empty<string>(), null);
        var router = new Router(_ =>
        {
            requests++;
            return Task.FromResult(Result<PriceBundle, PriceError>.Ok(Itad() with { LlmSupplement = candidate }));
        });
        var vm = new PriceSectionPageViewModel(new AppId(570), router, utcNow: () => now);
        await vm.RefreshAsync();
        Assert.False(vm.IsStale); // Exactly 24h is not yet more than 24h.
        Assert.Equal(1d, vm.QuoteOpacity);
        Assert.Equal(1d, vm.CandidateOpacity);
        var notifications = new List<string?>();
        vm.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);
        now = now.AddTicks(1);
        vm.RefreshFreshness();
        Assert.True(vm.IsStale);
        Assert.Equal(0.55, vm.QuoteOpacity);
        Assert.Equal(0.55, vm.CandidateOpacity);
        Assert.Contains("24", vm.Freshness);
        Assert.Contains("24", vm.CandidateFreshness);
        foreach (var property in new[] { nameof(vm.IsStale), nameof(vm.QuoteOpacity), nameof(vm.Freshness),
                     nameof(vm.CandidateOpacity), nameof(vm.CandidateFreshness) }) Assert.Contains(property, notifications);
        Assert.Equal(1, requests);
    }

    [WpfFact]
    public void Visible_Cancellation_Keeps_Freshness_While_Hide_And_Unload_Detach_Without_Requests()
    {
        var requests = 0;
        var page = new PriceSectionPage(new AppId(570), new Router(_ =>
        {
            requests++;
            return Task.FromResult(Result<PriceBundle, PriceError>.Ok(Itad()));
        }));
        var notifications = 0;
        page.ViewModel!.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(page.ViewModel.QuoteOpacity)) notifications++; };
        try
        {
            Assert.False(page.IsFreshnessRefreshActive);
            page.SetFreshnessRefreshActive(true); // Controlled visible lifecycle; no Window.Show.
            Assert.True(page.IsFreshnessRefreshActive);
            Assert.Equal(1, notifications);
            page.SetFreshnessRefreshActive(false); // Hidden page.
            Assert.False(page.IsFreshnessRefreshActive);
            page.RefreshVisibleFreshness();
            Assert.Equal(1, notifications);
            page.SetFreshnessRefreshActive(true);
            // RunExit cancels requests before actual removal. A rapid Back may
            // retain this same visible page without another Loaded/visibility event.
            page.CancelInFlight();
            Assert.True(page.IsFreshnessRefreshActive);
            var afterCancel = notifications;
            page.RefreshVisibleFreshness();
            Assert.Equal(afterCancel + 1, notifications);
            page.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.FrameworkElement.UnloadedEvent));
            Assert.False(page.IsFreshnessRefreshActive);
            var afterUnload = notifications;
            page.RefreshVisibleFreshness();
            Assert.Equal(afterUnload, notifications);
            Assert.Equal(0, requests);
        }
        finally { page.SetFreshnessRefreshActive(false); page.CancelInFlight(); }
    }
}
