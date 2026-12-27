using System.Windows;
using System.Windows.Threading;
using Swdm2.App.ViewModels;
using Xunit;

namespace Swdm2.UiTests.Tests.DeadButton;

/// <summary>
/// A3 死钮修复·族 2：requery 刷新缺口（逻辑层，反假绿）。
/// 修 2=ViewModelBase.RaisePropertyChanged 加 UI 线程守卫的
/// CommandManager.InvalidateRequerySuggested（裁决=方案 A，
/// docs/process/wave_2.1/a3_verdict_modify2.md）。
/// 任务书验收判据 3：断言 **CanExecuteChanged 事件触发**，**禁断 CanExecute 值**
/// （CanExecute 值变化=假绿：谓词变化与命令可用性是独立维度）。
/// 链：SetProperty→RaisePropertyChanged(修 2 guard=true on UI 线程）
///     →CommandManager.InvalidateRequerySuggested→RequerySuggested
///     →RelayCommand.CanExecuteChanged（RelayCommand.cs:28-32 订阅 RequerySuggested）。
/// RequerySuggested 派发=DispatcherPriority.Background 异步 → 改属性后让帧（Task.Delay 兜底）。
/// </summary>
public sealed class RequeryDeadButtonTests
{
    // 驱动进程 STA（WpfFact）；显式确保 Application 可用（同 ThemeServiceTests.cs:20-23
    // 先例）——guard 依赖 Application.Current.Dispatcher（产品 App 启动必然存在）。
    public RequeryDeadButtonTests()
    {
        if (Application.Current is null)
            new Application();
    }

    private sealed class MiniVm : ViewModelBase
    {
        private int _p;
        public int P { get => _p; set => SetProperty(ref _p, value); }
    }

    [WpfFact]
    public void Property_Change_On_Ui_Thread_Triggers_CanExecuteChanged()
    {
        var vm = new MiniVm();
        // CanExecute 恒 false=值不变（反假绿：只允许事件维度变化）
        var cmd = new RelayCommand(() => { }, () => false);
        var hits = 0;
        cmd.CanExecuteChanged += (s, e) => Interlocked.Increment(ref hits);

        Assert.False(cmd.CanExecute(null)); // 前提：谓词恒 false
        vm.P = 1; // 修 2 路径：UI 线程 SetProperty→RaisePropertyChanged→guard true→Invalidate

        // RequerySuggested=DispatcherPriority.Background 异步派发；UiTestsDriver 未 pump
        // WPF 帧（Program.cs:13-14 已知限制）→ 显式同步泵空 Background 队列再断言。
        Application.Current.Dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
        Assert.True(hits > 0,
            "CanExecuteChanged 未触发：RequerySuggested 链未通（修 2 回归）");
        Assert.False(cmd.CanExecute(null)); // 值仍 false=事件触发≠值变化（反假绿对照）
    }

    /// <summary>
    /// 判据 5 安全性断言：后台线程 RaisePropertyChanged 不得抛
    /// （无守卫时 CommandManager 非 UI 线程抛 InvalidOperationException）。
    /// 方案 A：后台跳过 requery=维持现状（裁决：回灌即时性缺口列未决项转 S1.x）。
    /// </summary>
    [WpfFact]
    public async Task Property_Change_On_Background_Thread_Does_Not_Throw()
    {
        var vm = new MiniVm();
        // 后台线程 SetProperty→RaisePropertyChanged→guard false→跳过 Invalidate；
        // 不抛 InvalidOperationException=guard 生效（判据 5）。Task.Run 异常会传播为失败。
        await Task.Run(() => vm.P = 1);
        Assert.Equal(1, vm.P); // 后台赋值本身生效
    }
}
