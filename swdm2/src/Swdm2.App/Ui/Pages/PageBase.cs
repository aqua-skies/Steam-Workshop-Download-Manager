using System.Windows;
using System.Windows.Controls;

namespace Swdm2.App.Ui.Pages;

/// <summary>Business state belongs to the page; navigation clocks belong to its outer presenter.</summary>
public abstract class PageBase : UserControl
{
    public static readonly DependencyProperty StateProperty =
        DependencyProperty.Register(nameof(State), typeof(PageState), typeof(PageBase), new PropertyMetadata(PageState.Empty));
    public PageState State
    {
        get => (PageState)GetValue(StateProperty);
        protected set => SetValue(StateProperty, value);
    }

    public virtual void SetNavigationActive(bool active) { }
    public virtual void RunEnter() => State = PageState.Content;
    public virtual void RunExit()
    {
        CancelInFlight();
        State = PageState.Exiting;
    }

    // Compatibility hook for existing callers. Never overwrite page-local transforms or
    // stop idle/hover clocks: those components own their lifetime, including Unloaded.
    public virtual void StopAnimations() { }
    public virtual void CancelInFlight()
    {
        if (DataContext is IInFlightCancellation cancellation) cancellation.CancelInFlight();
    }
    internal void RestoreContentState() => State = PageState.Content;
    private protected virtual IEnumerable<FrameworkElement> EnumerateAnimatableChildren()
    {
        for (var i = 0; i < VisualChildrenCount; i++)
            if (GetVisualChild(i) is FrameworkElement element) yield return element;
    }
}

public enum PageState { Empty, Loading, Content, Exiting }

