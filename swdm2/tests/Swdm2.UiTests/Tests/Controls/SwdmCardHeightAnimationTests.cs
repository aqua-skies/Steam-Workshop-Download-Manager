using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Swdm2.App.Ui.Controls;
using Xunit;

namespace Swdm2.UiTests.Tests.Controls;

public sealed class SwdmCardHeightAnimationTests
{
    [WpfFact]
    public async Task Auto_Height_Collapse_Expand_Pumps_Without_Dispatcher_Error_And_Resumes_Layout()
    {
        await WithCard(async (card, window) =>
        {
            Assert.True(double.IsNaN(card.Height));
            card.IsExpanded = false;
            await Task.Delay(300);
            Assert.Equal(40, card.Height);
            card.IsExpanded = true;
            await Task.Delay(300);
            Assert.True(double.IsNaN(card.Height));
            Assert.False(card.HasAnimatedProperties);
            var root = (Grid)card.FindName("RootGrid");
            var beforeGrowth = card.ActualHeight;
            root.MinHeight = beforeGrowth + 60;
            // Drain queued animation/layout invalidations before checking parent-constrained size.
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            card.UpdateLayout();
            // Layout arithmetic at fractional DPI can differ by a few floating-point ULPs.
            Assert.True(card.ActualHeight + 0.000001 >= root.MinHeight,
                $"Auto card must follow content growth: before={beforeGrowth:R}, actual={card.ActualHeight:R}, " +
                $"desired={card.DesiredSize.Height:R}, height={card.Height:R}, base={card.GetAnimationBaseValue(FrameworkElement.HeightProperty)}, " +
                $"animated={card.HasAnimatedProperties}, measureValid={card.IsMeasureValid}, arrangeValid={card.IsArrangeValid}, " +
                $"rootActual={root.ActualHeight:R}, rootDesired={root.DesiredSize.Height:R}, rootMin={root.MinHeight:R}, " +
                $"windowActual={window.ActualHeight:R}, windowContent={window.Content?.GetType().Name}");
        });
    }

    [WpfFact]
    public async Task Rapid_Reversal_And_Unload_Remove_Clocks_And_Preserve_Explicit_Height()
    {
        await WithCard(async (card, window) =>
        {
            card.Height = 180;
            card.UpdateLayout();
            card.IsExpanded = false;
            await Task.Delay(25);
            card.IsExpanded = true;
            await Task.Delay(25);
            card.IsExpanded = false;
            await Task.Delay(300);
            Assert.Equal(40, card.Height);
            card.IsExpanded = true;
            // Removal cancels an in-flight transition, not just an already completed clock.
            window.Content = null;
            await Task.Delay(300);
            Assert.Equal(180, card.Height);
            Assert.False(card.HasAnimatedProperties);
            window.Content = card;
            await Task.Delay(30);
            card.IsExpanded = false;
            await Task.Delay(300);
            card.IsExpanded = true;
            await Task.Delay(300);
            Assert.Equal(180, card.Height);
        });
    }

    [WpfFact]
    public async Task Reduced_Motion_Change_Settles_InFlight_Transition_And_Unloaded_Toggles_Leave_No_Clock()
    {
        await WithCard(async (card, window) =>
        {
            card.IsExpanded = false;
            await Task.Delay(25);
            MotionPreferences.UserReducedMotion = true;
            Assert.Equal(40, card.Height);
            Assert.False(card.HasAnimatedProperties);
            card.IsExpanded = true;
            Assert.True(double.IsNaN(card.Height));
            Assert.False(card.HasAnimatedProperties);
            window.Content = null;
            await Task.Delay(30);
            MotionPreferences.UserReducedMotion = false;
            card.IsExpanded = false;
            card.IsExpanded = true;
            await Task.Delay(300);
            Assert.True(double.IsNaN(card.Height));
            Assert.False(card.HasAnimatedProperties);
        });
    }

    private static async Task WithCard(Func<SwdmCard, Window, Task> exercise)
    {
        var errors = new List<Exception>();
        var dispatcher = Dispatcher.CurrentDispatcher;
        void Observe(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            errors.Add(e.Exception);
            // Observe and fail this test rather than leaking a clock exception into another test.
            e.Handled = true;
        }
        var previous = MotionPreferences.UserReducedMotion;
        var card = new SwdmCard { VerticalAlignment = VerticalAlignment.Top };
        foreach (var theme in new[] { "Common", "Accent", "Dark" })
            card.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{theme}.xaml")
            });
        card.Resources["swdm-MotionFast"] = new Duration(TimeSpan.FromMilliseconds(120));
        card.Resources["swdm-MotionSlow"] = new Duration(TimeSpan.FromMilliseconds(120));
        var window = new Window { Width = 360, Height = 320, Content = card, ShowInTaskbar = false };
        dispatcher.UnhandledException += Observe;
        try
        {
            MotionPreferences.UserReducedMotion = false;
            window.Show();
            await Task.Delay(30);
            await exercise(card, window);
        }
        finally
        {
            window.Content = null;
            window.Close();
            MotionPreferences.UserReducedMotion = previous;
            // Drain render/animation work while the exception observer still belongs to this test.
            await Task.Delay(160);
            dispatcher.UnhandledException -= Observe;
        }
        Assert.Empty(errors);
    }
}
