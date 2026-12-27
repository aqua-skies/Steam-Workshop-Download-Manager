using Swdm2.App.Ui.Pages;

namespace Swdm2.App.Views;

/// <summary>
/// download page (D3.5b minimum testable skeleton; D5.3 改基类 PageBase)。
/// IDM-style row look deferred to D5.7.
/// </summary>
public partial class DownloadsPage : PageBase
{
    public DownloadsPage()
    {
        InitializeComponent();
        AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent,
            new System.Windows.RoutedEventHandler(CompletionDetailsClicked), handledEventsToo: true);
    }

    private static void CompletionDetailsClicked(object sender, System.Windows.RoutedEventArgs e)
    {
        if (e.OriginalSource is not System.Windows.FrameworkElement button
            || System.Windows.Automation.AutomationProperties.GetAutomationId(button)
                != "DownloadsPage_TaskList_Item_CompletionButton") return;
        var completed = button.DataContext is Swdm2.App.ViewModels.DownloadTaskRowViewModel { IsCompleted: true };
        Swdm2.App.Logging.SwdmLogging.Information($"CompletionDetails phase=click completed={completed} handled={e.Handled}");
    }
}
