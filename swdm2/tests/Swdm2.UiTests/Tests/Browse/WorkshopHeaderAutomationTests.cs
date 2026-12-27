using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Swdm2.App.Ui.Pages;
using Xunit;

namespace Swdm2.UiTests.Tests.Browse;

public sealed class WorkshopHeaderAutomationTests
{
    [WpfFact]
    public void Hub_Header_Name_Tracks_Game_Title()
    {
        // No GameId: Loaded updates the header but cannot create a section or request a source.
        var hub = new GameHubPage { GameName = "测试游戏" };
        var label = (Label)hub.FindName("CurrentGameLabel");
        hub.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        Assert.Equal("WorkshopBrowsePage_CurrentGameLabel", AutomationProperties.GetAutomationId(label));
        Assert.Equal("测试游戏", AutomationProperties.GetName(label));
        hub.GameName = "另一个游戏";
        hub.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        Assert.Equal("另一个游戏", AutomationProperties.GetName(label));
    }

    [WpfFact]
    public void Browse_Header_Restores_Standalone_Ids_After_Hub_Removal()
    {
        // Use the existing visual root without selecting a section or loading a source.
        var hub = new GameHubPage();
        var root = (Grid)hub.Content;
        var browse = new WorkshopBrowsePage();
        root.Children.Add(browse);
        hub.Measure(new Size(900, 600));
        hub.Arrange(new Rect(0, 0, 900, 600));
        hub.UpdateLayout();
        browse.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        var header = (StackPanel)browse.FindName("StandaloneGameHeader");
        var label = (TextBlock)browse.FindName("StandaloneGameLabel");
        var button = (Button)browse.FindName("StandaloneSwitchButton");
        Assert.Equal(Visibility.Collapsed, header.Visibility);
        Assert.Equal("WorkshopStandalone_CurrentGameLabel", AutomationProperties.GetAutomationId(label));
        Assert.Equal("WorkshopStandalone_SwitchGameButton", AutomationProperties.GetAutomationId(button));

        root.Children.Remove(browse);
        browse.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        Assert.Equal(Visibility.Visible, header.Visibility);
        Assert.Equal("WorkshopBrowsePage_CurrentGameLabel", AutomationProperties.GetAutomationId(label));
        Assert.Equal("WorkshopBrowsePage_SwitchGameButton", AutomationProperties.GetAutomationId(button));
        browse.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
    }
}
