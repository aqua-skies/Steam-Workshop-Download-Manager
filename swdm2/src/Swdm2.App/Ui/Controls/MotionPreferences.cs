using System.ComponentModel;
using System.Windows;

namespace Swdm2.App.Ui.Controls;

/// <summary>Shared visual preference; task state and timing never depend on animation.</summary>
public static class MotionPreferences
{
    private static bool _userReducedMotion;
    public static event EventHandler? Changed;

    static MotionPreferences() => SystemParameters.StaticPropertyChanged += SystemPreferenceChanged;

    public static bool UserReducedMotion
    {
        get => _userReducedMotion;
        set
        {
            if (_userReducedMotion == value) return;
            _userReducedMotion = value;
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }

    public static bool ReduceMotion => _userReducedMotion || !SystemParameters.ClientAreaAnimation;

    private static void SystemPreferenceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SystemParameters.ClientAreaAnimation) or null or "")
            Changed?.Invoke(null, EventArgs.Empty);
    }
}
