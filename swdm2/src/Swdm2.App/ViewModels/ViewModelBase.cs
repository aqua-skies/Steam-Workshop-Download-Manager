using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Runtime.CompilerServices;

namespace Swdm2.App.ViewModels;

/// <summary>
/// MVVM base（D3.5b 最小骨架）：INotifyPropertyChanged + SetProperty。
/// 皮肤级实现（CommunityToolkit.Mvvm 源生成器）留 D5 统一切换；本阶段手写零依赖。
/// </summary>
public abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        RaisePropertyChanged(propertyName);
        return true;
    }

    /// <summary>
    /// 触发属性变更通知，并在 UI 线程上使所有命令重查 CanExecute
    /// （RequerySuggested→RelayCommand.CanExecuteChanged）。
    /// **A3 修 2·判据 5**（裁决=sysfeat-lead 方案 A，docs/process/wave_2.1/a3_verdict_modify2.md）：
    /// 仅当调用方在 UI 线程才调 CommandManager.InvalidateRequerySuggested
    /// （CommandManager 非 UI 线程调用抛 InvalidOperationException；已核实后台调用点=
    /// WorkshopBrowsePageViewModel.LoadFromSourceAsync :202 ConfigureAwait(false) 续接后
    /// :207/:212/:214/:218/:231 SetProperty 链）。后台调用点维持现状（纯增量零退化；
    /// 后台回灌即时性缺口列未决项转 S1.x）。null-safe：无 Application（设计期/单元测试）跳过。
    /// </summary>
    protected void RaisePropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        if (Application.Current?.Dispatcher.CheckAccess() == true)
            CommandManager.InvalidateRequerySuggested();
    }
}
