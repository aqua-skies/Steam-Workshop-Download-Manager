using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.UiTests.Tests.Browse;

/// <summary>
/// G-IA M-IA4 §2.3 在途请求取消（g_ia_plan §2.2/§2.3 行为级落地）：
/// 游戏 A 加载途中切到 B ⇒ A 的迟到结果不写入 B 的 UI（过期结果不落 UI）。
/// <para>确定性机制：DeferredSource 用 TaskCompletionSource 把 FetchAsync 的完成
/// 时刻交由测试控制（在途=未完成 TCS；完成=TrySetResult），无真实网络、无计时器。
/// 契约三断言：</para>
/// <list type="number">
/// <item>A 迟到结果（B 尚在途）=不写入（PageItems 保持空/不被污染）+ B 的加载
/// 必须真实发起（不能被 IsLoading 守卫吞掉=切换后 B 永不加载的缺陷）。</item>
/// <item>A 迟到结果（B 已渲染）=不覆盖 B 的条目。</item>
/// <item>同游戏在途二次加载=幂等不重发（D9.2 语义保留，GameSelect 同族）。</item>
/// </list>
/// <para>实现侧落点=WorkshopBrowsePageViewModel.LoadFromSourceAsync 的
/// CTS 取消 + token/GameId 双重守卫（GameSelectPageViewModel:101-103 付学费范式）。</para>
/// </summary>
public sealed class InFlightCancellationTests
{
    private static readonly AppId AppA = new(4000);
    private static readonly AppId AppB = new(550);

    /// <summary>
    /// 契约主断言：A 迟到结果不写入 B 的 UI（B 在途时序）。
    /// 红（修复前）：A 的迟到条目写入 SectionGameId=B 的 VM（UI 渲染 A 的过期列表）
    /// + B 的 Fetch 从未发起（IsLoading 守卫吞掉 B 的加载）。
    /// </summary>
    [WpfFact]
    public async Task Late_Result_From_Game_A_Does_Not_Leak_Into_Game_B_While_B_Loading()
    {
        var vm = new WorkshopBrowsePageViewModel(Array.Empty<WorkshopBrowseItem>());
        var srcA = new DeferredSource();
        var srcB = new DeferredSource();

        // 进游戏 A：守卫失效（首次）→ 发起 A 的加载（在途，TCS 未完成）
        Assert.True(vm.EnsureSectionGame(AppA));
        var loadA = vm.LoadFromSourceAsync(srcA, AppA);
        Assert.True(vm.IsLoading);

        // 切到游戏 B：缓存失效 → 发起 B 的加载（A 仍在途=被 B 的入口取消）
        Assert.True(vm.EnsureSectionGame(AppB));
        var loadB = vm.LoadFromSourceAsync(srcB, AppB);
        Assert.Equal(AppB, vm.SectionGameId);

        // A 的迟到结果到达（B 尚未完成）
        srcA.Complete(Entry("A-late"));
        await loadA;

        // 契约断言 1：A 的迟到结果不落 UI（PageItems 为空=B 在途的诚实中间态）
        Assert.Empty(vm.PageItems);
        Assert.Equal(0, vm.SourceCount);
        Assert.Equal(AppB, vm.SectionGameId);

        // 契约断言 2：B 的加载必须真实发起（切换不是吞加载）
        Assert.Equal(1, srcB.FetchCount);

        // B 完成 → B 的条目渲染（迟到 A 未抢占 UI）
        srcB.Complete(Entry("B-item"));
        await loadB;
        Assert.Equal("B-item", Assert.Single(vm.PageItems).Title);
        Assert.Equal(AppB, vm.PageItems[0].AppId);
        Assert.Null(vm.ErrorMessage);
        Assert.False(vm.IsLoading);
    }

    /// <summary>
    /// 契约断言（时序二）：B 已渲染后 A 才迟到 ⇒ A 不覆盖 B 的条目。
    /// 红（修复前）：A 完成后无条件写 _source/Rebuild ⇒ B 的 UI 被 A 覆盖。
    /// </summary>
    [WpfFact]
    public async Task Late_Result_From_Game_A_Does_Not_Overwrite_Rendered_B()
    {
        var vm = new WorkshopBrowsePageViewModel(Array.Empty<WorkshopBrowseItem>());
        var srcA = new DeferredSource();
        var srcB = new DeferredSource();

        Assert.True(vm.EnsureSectionGame(AppA));
        var loadA = vm.LoadFromSourceAsync(srcA, AppA);
        Assert.True(vm.EnsureSectionGame(AppB));
        var loadB = vm.LoadFromSourceAsync(srcB, AppB);

        // B 先完成并渲染
        srcB.Complete(Entry("B-item"));
        await loadB;
        Assert.Equal("B-item", Assert.Single(vm.PageItems).Title);

        // A 迟到到达（B 已渲染）
        srcA.Complete(Entry("A-late"));
        await loadA;

        // 契约断言：B 的渲染不被 A 覆盖
        Assert.Equal("B-item", Assert.Single(vm.PageItems).Title);
        Assert.Equal(AppB, vm.SectionGameId);
        Assert.Null(vm.ErrorMessage);
    }

    /// <summary>
    /// 同游戏在途二次加载=幂等不重发（D9.2 语义；GameSelect 同族防抖语义）。
    /// 切换游戏的取消语义不能误伤同游戏重入（重复 Enter 同一游戏=幂等）。
    /// </summary>
    [WpfFact]
    public async Task Same_Game_Second_Load_While_In_Flight_Is_Idempotent()
    {
        var vm = new WorkshopBrowsePageViewModel(Array.Empty<WorkshopBrowseItem>());
        Assert.True(vm.EnsureSectionGame(AppA));
        var srcA = new DeferredSource();

        var first = vm.LoadFromSourceAsync(srcA, AppA);
        var second = vm.LoadFromSourceAsync(srcA, AppA); // 同游戏在途⇒幂等 return

        Assert.Equal(1, srcA.FetchCount);
        srcA.Complete(Entry("A1"));
        await first;
        await second;
        Assert.Equal("A1", Assert.Single(vm.PageItems).Title);
        Assert.Equal(AppA, vm.SectionGameId);
        Assert.False(vm.IsLoading);
    }

    private static IReadOnlyList<WorkshopBrowseEntry> Entry(string title)
        => new[] { new WorkshopBrowseEntry("100001", title, Array.Empty<string>()) };

    /// <summary>
    /// 可控行为的工坊源：FetchAsync 的完成由 TCS 控制（在途/完成/被取消）。
    /// ct 注册=VM 内部 CTS 取消时 TCS 转 Canceled（修复后 A 被取消的落点）。
    /// </summary>
    private sealed class DeferredSource : IWorkshopBrowseSource
    {
        private readonly TaskCompletionSource<Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>> _tcs = new();
        public int FetchCount { get; private set; }

        public Task<Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>> FetchAsync(
            WorkshopBrowseQuery query, CancellationToken ct = default)
        {
            FetchCount++;
            ct.Register(() => _tcs.TrySetCanceled());
            return _tcs.Task;
        }

        public void Complete(IReadOnlyList<WorkshopBrowseEntry> entries)
            => _tcs.TrySetResult(Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>.Ok(entries));
    }
}
