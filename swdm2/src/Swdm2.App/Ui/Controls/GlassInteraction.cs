using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace Swdm2.App.Ui.Controls;

/// <summary>
/// Visual feedback for a stable ButtonBase hit frame. Never handles input, captures the mouse,
/// invokes a command, or changes layout. Every animation replaces the previous property clock.
/// </summary>
public static class GlassInteraction
{
    internal const double ReleaseFrequency = 59;
    internal const double ReleaseDamping = 0.26;
    public static readonly DependencyProperty EnableProperty = DependencyProperty.RegisterAttached(
        "Enable", typeof(bool), typeof(GlassInteraction), new PropertyMetadata(false, EnableChanged));

    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State", typeof(State), typeof(GlassInteraction));

    public static void SetEnable(DependencyObject element, bool value) => element.SetValue(EnableProperty, value);
    public static bool GetEnable(DependencyObject element) => (bool)element.GetValue(EnableProperty);

    private static void EnableChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        if (element is not ButtonBase button) return;
        (button.GetValue(StateProperty) as State)?.Detach();
        button.ClearValue(StateProperty);
        if ((bool)args.NewValue)
            button.SetValue(StateProperty, new State(button));
    }

    private sealed class State
    {
        private static readonly DependencyPropertyDescriptor PressedDescriptor =
            DependencyPropertyDescriptor.FromProperty(ButtonBase.IsPressedProperty, typeof(ButtonBase))
            ?? throw new InvalidOperationException("ButtonBase.IsPressed is unavailable.");

        private readonly ButtonBase _button;
        private readonly KeyEventHandler _keyDownHandler;
        private readonly KeyEventHandler _keyUpHandler;
        private Border? _chrome;
        private Border? _edge;
        private Border? _reducedFill;
        private Border? _shadow;
        private ScaleTransform? _scale;
        private TranslateTransform? _shift;
        private Window? _window;
        private bool _active;
        private bool _hovered;
        private bool _pressed;
        private Key _heldKey;
        private readonly Dictionary<(IAnimatable, DependencyProperty), (SpringDoubleAnimation Motion, AnimationClock Clock)> _motions = new();

        public State(ButtonBase button)
        {
            _button = button;
            _keyDownHandler = KeyDown;
            _keyUpHandler = KeyUp;
            button.Loaded += Loaded;
            button.Unloaded += Unloaded;
            if (button.IsLoaded) Activate();
        }

        public void Detach()
        {
            _button.Loaded -= Loaded;
            _button.Unloaded -= Unloaded;
            Deactivate();
        }

        private void Loaded(object sender, RoutedEventArgs args) => Activate();
        private void Unloaded(object sender, RoutedEventArgs args) => Deactivate();

        private void Activate()
        {
            if (_active) return;
            _active = true;
            BindChrome();
            _hovered = _button.IsMouseOver;
            _button.MouseEnter += MouseEnter;
            _button.MouseLeave += MouseLeave;
            _button.IsEnabledChanged += EnabledChanged;
            _button.LostKeyboardFocus += FocusLost;
            _button.AddHandler(Keyboard.PreviewKeyDownEvent, _keyDownHandler, true);
            _button.AddHandler(Keyboard.PreviewKeyUpEvent, _keyUpHandler, true);
            PressedDescriptor.AddValueChanged(_button, PressedChanged);
            MotionPreferences.Changed += PreferenceChanged;
            _window = Window.GetWindow(_button);
            if (_window is not null) _window.StateChanged += WindowStateChanged;
            HoverChanged();
        }

        private void Deactivate()
        {
            if (!_active) return;
            _active = false;
            _button.MouseEnter -= MouseEnter;
            _button.MouseLeave -= MouseLeave;
            _button.IsEnabledChanged -= EnabledChanged;
            _button.LostKeyboardFocus -= FocusLost;
            _button.RemoveHandler(Keyboard.PreviewKeyDownEvent, _keyDownHandler);
            _button.RemoveHandler(Keyboard.PreviewKeyUpEvent, _keyUpHandler);
            PressedDescriptor.RemoveValueChanged(_button, PressedChanged);
            MotionPreferences.Changed -= PreferenceChanged;
            if (_window is not null) _window.StateChanged -= WindowStateChanged;
            _window = null;
            _heldKey = Key.None;
            _pressed = false;
            _hovered = false;
            Reset();
        }

        private bool Available => _active && _button.IsEnabled && _window?.WindowState != WindowState.Minimized;
        private double RestY => _hovered ? Number("swdm-ButtonHoverLift", -1.5) : 0;

        private bool BindChrome()
        {
            _button.ApplyTemplate();
            var chrome = _button.Template?.FindName("Chrome", _button) as Border;
            if (ReferenceEquals(chrome, _chrome)) return chrome is not null;
            Reset();
            _chrome = chrome;
            if (chrome is null) return false;
            _scale = new ScaleTransform(1, 1);
            _shift = new TranslateTransform();
            var group = new TransformGroup();
            group.Children.Add(_scale);
            group.Children.Add(_shift);
            chrome.RenderTransformOrigin = new Point(0.5, 0.5);
            chrome.RenderTransform = group;
            _edge = _button.Template?.FindName("HoverEdge", _button) as Border;
            _reducedFill = _button.Template?.FindName("ReducedFeedbackFill", _button) as Border;
            _shadow = _button.Template?.FindName("ShadowLayer", _button) as Border;
            if (_shadow is not null)
            {
                // Template Freezables can be frozen/shared. Each button owns its mutable decoration.
                if (_shadow.Effect is DropShadowEffect shadowEffect)
                    _shadow.Effect = shadowEffect.CloneCurrentValue();
                _shadow.RenderTransformOrigin = chrome.RenderTransformOrigin;
                _shadow.RenderTransform = group;
            }
            return true;
        }

        private void MouseEnter(object sender, MouseEventArgs args) { _hovered = true; HoverChanged(); }
        private void MouseLeave(object sender, MouseEventArgs args) { _hovered = false; HoverChanged(); }
        private void PressedChanged(object? sender, EventArgs args) => SetPressed(_button.IsPressed || _heldKey != Key.None);

        private void KeyDown(object sender, KeyEventArgs args)
        {
            if (args.Key is not (Key.Space or Key.Enter) || args.IsRepeat || !Available) return;
            _heldKey = args.Key;
            SetPressed(true);
        }

        private void KeyUp(object sender, KeyEventArgs args)
        {
            if (args.Key != _heldKey) return;
            _heldKey = Key.None;
            SetPressed(_button.IsPressed);
        }

        private void FocusLost(object sender, KeyboardFocusChangedEventArgs args)
        {
            _heldKey = Key.None;
            SetPressed(_button.IsPressed);
        }

        private void EnabledChanged(object sender, DependencyPropertyChangedEventArgs args)
        {
            if (!_button.IsEnabled)
            {
                _heldKey = Key.None;
                _pressed = false;
                Reset();
            }
            else HoverChanged();
        }

        private void PreferenceChanged(object? sender, EventArgs args)
        {
            if (!_button.Dispatcher.CheckAccess())
            {
                _button.Dispatcher.BeginInvoke(new Action(() => PreferenceChanged(sender, args)));
                return;
            }
            Reset();
            if (_active) HoverChanged();
        }

        private void WindowStateChanged(object? sender, EventArgs args)
        {
            _heldKey = Key.None;
            _pressed = false;
            Reset();
            if (Available) HoverChanged();
        }

        private void HoverChanged()
        {
            if (!BindChrome()) return;
            if (!Available) { Reset(); return; }
            if (MotionPreferences.ReduceMotion) { ReducedFeedback(); return; }
            Edge(_hovered || _pressed);
            if (_pressed) return;
            Spring(_shift!, TranslateTransform.YProperty, RestY, 32, 0.85);
            if (_shadow?.Effect is DropShadowEffect effect)
                Spring(effect, DropShadowEffect.ShadowDepthProperty,
                    _hovered ? Number("swdm-ShadowDepthHover", 10) : Number("swdm-ShadowDepth", 7), 32, 0.85);
        }

        private void SetPressed(bool pressed)
        {
            if (_pressed == pressed) return;
            _pressed = pressed;
            if (!BindChrome()) return;
            if (!Available) { Reset(); return; }
            if (MotionPreferences.ReduceMotion) { ReducedFeedback(); return; }
            Edge(_hovered || pressed);
            var targetScale = pressed ? Math.Clamp(Number("swdm-ButtonPressScale", 0.975), 0.975, 1) : 1;
            // Critical press reaches 98% of compression by 75ms; release carries its actual momentum.
            var frequency = pressed ? 80 : ReleaseFrequency;
            var damping = pressed ? 1 : ReleaseDamping;
            Spring(_scale!, ScaleTransform.ScaleXProperty, targetScale, frequency, damping);
            Spring(_scale!, ScaleTransform.ScaleYProperty, targetScale, frequency, damping);
            Spring(_shift!, TranslateTransform.YProperty,
                pressed ? RestY + Number("swdm-ButtonPressDepth", 1) : RestY, pressed ? 80 : 32, pressed ? 1 : 0.85);
        }

        private void Edge(bool highlighted)
        {
            if (_edge is null) return;
            Tween(_edge, UIElement.OpacityProperty, highlighted ? 1 : 0,
                MotionPreferences.ReduceMotion ? Duration("swdm-MotionReduced", 100) : Duration("swdm-MotionColor", 140));
        }

        private void ReducedFeedback()
        {
            // Reduced motion removes movement and clocks, not interaction feedback.
            Reset();
            var highlighted = _hovered || _pressed;
            if (_edge is not null) Clear(_edge, UIElement.OpacityProperty, highlighted ? 1 : 0);
            if (_reducedFill is not null)
            {
                _reducedFill.SetResourceReference(Border.BackgroundProperty,
                    _pressed ? "swdm-SurfaceSelectedBrush" : "swdm-SurfaceCardHoverBrush");
                Clear(_reducedFill, UIElement.OpacityProperty, highlighted ? 1 : 0);
            }
        }

        private void Reset()
        {
            if (_scale is not null)
            {
                Clear(_scale, ScaleTransform.ScaleXProperty, 1);
                Clear(_scale, ScaleTransform.ScaleYProperty, 1);
            }
            if (_shift is not null) Clear(_shift, TranslateTransform.YProperty, 0);
            if (_edge is not null) Clear(_edge, UIElement.OpacityProperty, 0);
            if (_reducedFill is not null) Clear(_reducedFill, UIElement.OpacityProperty, 0);
            if (_shadow?.Effect is DropShadowEffect effect)
                Clear(effect, DropShadowEffect.ShadowDepthProperty, Number("swdm-ShadowDepth", 7));
        }

        private double Number(string key, double fallback) => _button.TryFindResource(key) is double value ? value : fallback;
        private TimeSpan Duration(string key, double fallbackMs) =>
            _button.TryFindResource(key) is Duration { HasTimeSpan: true } duration
                ? duration.TimeSpan : TimeSpan.FromMilliseconds(fallbackMs);

        private void Clear(IAnimatable target, DependencyProperty property, double value)
        {
            _motions.Remove((target, property));
            target.BeginAnimation(property, null);
            ((DependencyObject)target).SetValue(property, value);
        }

        private void Tween(IAnimatable target, DependencyProperty property, double value, TimeSpan duration)
            => Spring(target, property, value, Math.Clamp(6 / Math.Max(duration.TotalSeconds, 0.03), 20, 100), 1);

        private void Spring(IAnimatable target, DependencyProperty property, double value, double frequency, double damping)
        {
            var key = (target, property);
            var current = new SpringSample((double)((DependencyObject)target).GetValue(property), 0);
            if (_motions.TryGetValue(key, out var previous))
                current = previous.Clock.CurrentState == ClockState.Stopped
                    ? new SpringSample(previous.Motion.Target, 0)
                    : previous.Motion.Sample(previous.Clock.CurrentTime?.TotalSeconds ?? 0);
            // Replacement uses the same position AND velocity at the current WPF clock time.
            var animation = new SpringDoubleAnimation
            {
                Start = current.Position, Velocity = current.Velocity, Target = value,
                Frequency = frequency, Damping = damping,
                Duration = TimeSpan.FromSeconds(1.5), FillBehavior = FillBehavior.Stop
            };
            target.BeginAnimation(property, null);
            ((DependencyObject)target).SetValue(property, value);
            var clock = animation.CreateClock();
            _motions[key] = (animation, clock);
            target.ApplyAnimationClock(property, clock, HandoffBehavior.SnapshotAndReplace);
        }
    }
}
