using System;
using System.Windows;
using System.Windows.Controls;
using Swdm2.App.Navigation;
using Swdm2.App.Ui.Pages;
using Swdm2.App.ViewModels;
using Xunit;

namespace Swdm2.UiTests.Tests.DeadButton;

/// <summary>
/// 返回按钮逻辑回归：不同路由在 Navigate 返回前提交历史并启用命令，
/// GoBack 清空历史后禁用命令；同目的重复导航不制造返回历史。
/// 此处直接检查 CanExecute，不依赖动画或 Dispatcher 计时。
/// </summary>
public sealed class GoBackDeadButtonTests
{
    private sealed class DummyPage : PageBase
    {
        public DummyPage() { Content = new Grid(); }
    }

    private sealed class DummyDestinationPage : PageBase
    {
        public DummyDestinationPage() { Content = new Grid(); }
    }

    /// <summary>导航推栈=CanExecute 立即变真（逻辑层直接断言）。</summary>
    [WpfFact]
    public void Navigate_Enables_GoBack_Command_Logic()
    {
        var host = new ContentControl();
        // PageNavigationService/PageBase 读宿主 swdm-Motion* 资源 key
        // （真实 MainWindow 的 PageHost 在 xaml 声明；测试合并 Common.xaml)
        host.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Swdm2.App;component/Ui/Themes/Common.xaml"),
        });
        var nav = new PageNavigationService();
        nav.Attach(host);

        nav.Initialize<DummyPage>();
        var cmd = new RelayCommand(() => nav.GoBack(), () => nav.BackStackDepth > 0);
        Assert.False(cmd.CanExecute(null)); // 初始栈空

        nav.Navigate<DummyDestinationPage>(); // 不同路由同步推栈
        Assert.Equal(1, nav.BackStackDepth);
        Assert.IsType<DummyDestinationPage>(host.Content);
        Assert.True(cmd.CanExecute(null)); // 导航后可返回=死钮修复
    }

    /// <summary>GoBack 弹栈后栈空=CanExecute 回假（钮禁用态自洽）。</summary>
    [WpfFact]
    public void GoBack_After_Navigate_Pops_And_Disables()
    {
        var host = new ContentControl();
        // PageNavigationService/PageBase 读宿主 swdm-Motion* 资源 key
        // （真实 MainWindow 的 PageHost 在 xaml 声明；测试合并 Common.xaml)
        host.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Swdm2.App;component/Ui/Themes/Common.xaml"),
        });
        var nav = new PageNavigationService();
        nav.Attach(host);
        nav.Initialize<DummyPage>();

        var original = nav.Current;
        var cmd = new RelayCommand(() => nav.GoBack(), () => nav.BackStackDepth > 0);
        Assert.False(cmd.CanExecute(null));
        nav.Navigate<DummyDestinationPage>();
        Assert.Equal(1, nav.BackStackDepth);
        Assert.True(cmd.CanExecute(null));
        Assert.True(nav.GoBack()); // 弹栈成功
        Assert.Equal(0, nav.BackStackDepth);
        Assert.Same(original, nav.Current);
        Assert.Same(original, host.Content);
        Assert.False(cmd.CanExecute(null)); // 栈空=禁用（不自相矛盾）
    }

    /// <summary>重复目的地不构造新页、不推栈，也不错误启用返回命令。</summary>
    [WpfFact]
    public void Duplicate_Destination_Does_Not_Create_Back_History()
    {
        var host = new ContentControl();
        var nav = new PageNavigationService();
        nav.Attach(host);
        nav.Initialize<DummyPage>();
        var original = nav.Current;
        var cmd = new RelayCommand(() => nav.GoBack(), () => nav.BackStackDepth > 0);
        var factoryCalls = 0;

        nav.Navigate<DummyPage>(() => { factoryCalls++; return new DummyPage(); });
        Assert.Equal(0, factoryCalls);
        Assert.Equal(0, nav.BackStackDepth);
        Assert.Same(original, nav.Current);
        Assert.Same(original, host.Content);
        Assert.False(cmd.CanExecute(null));
        Assert.False(nav.GoBack());

        nav.Navigate<DummyDestinationPage>();
        var destination = nav.Current;
        nav.Navigate<DummyDestinationPage>(() => { factoryCalls++; return new DummyDestinationPage(); });
        Assert.Equal(0, factoryCalls);
        Assert.Equal(1, nav.BackStackDepth);
        Assert.Same(destination, nav.Current);
        Assert.Same(destination, host.Content);
        Assert.True(cmd.CanExecute(null));

        Assert.True(nav.GoBack());
        Assert.Same(original, nav.Current);
        Assert.Same(original, host.Content);
        Assert.Equal(0, nav.BackStackDepth);
        Assert.False(cmd.CanExecute(null));
        Assert.False(nav.GoBack());
    }

}
