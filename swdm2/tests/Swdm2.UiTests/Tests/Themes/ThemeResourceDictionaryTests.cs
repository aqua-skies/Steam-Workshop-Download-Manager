using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Swdm2.App.Ui.Themes;
using Xunit;
// [WpfFact] only (SP-2: xunit.core↔xunit.v3.core [Fact] ambiguity — new tests use WpfFact)

namespace Swdm2.UiTests.Tests.Themes;

/// <summary>
/// t2 visual_system_2.0.md §1.5 单一事实来源一致性测试（沙箱可跑的逻辑层全覆盖）：
/// - Light ≡ Dark 键集严格相等（切换无键缺失）
/// - 全键 swdm- 前缀（防第三方冲突，架构 A3）
/// - 双资源律：每个颜色令牌成对 Color + Brush，且 Brush.Color 同源
/// - WCAG 对比度断言（正文 ≥4.5:1；t2 §1.2 无障碍基线）
/// - 换 Accent.xaml 即换皮机制（合并覆盖语义，后者胜出）
/// - Common/Accent 主题无关资源存在性
/// 截图像素六清单（§4）= ENV-DOWNGRADE 桌面通道复跑（沙箱无桌面合成：Capture 全黑，
/// 环境容忍门模式同 D3.3/D4.1 Online；逻辑层的切换无闪烁等价断言在 ThemeServiceTests）。
/// </summary>
public sealed class ThemeResourceDictionaryTests
{
    private static readonly string AppRoot = TestProjectPaths.AppSource;

    private static readonly string ThemesRoot = Path.Combine(AppRoot, "Ui", "Themes");

    private static ResourceDictionary LoadXaml(string name)
    {
        var path = Path.Combine(ThemesRoot, name);
        Assert.True(File.Exists(path), $"theme dictionary missing: {path}");
        return new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{name}", UriKind.Absolute)
        };
    }

    private static IEnumerable<string> KeyNames(ResourceDictionary d)
        => d.Keys.Cast<string>().OrderBy(k => k);

    [WpfFact]
    public void Warning_Text_Remains_Readable_On_The_Actual_Card_In_Both_Themes()
    {
        foreach (var theme in new[] { "Light.xaml", "Dark.xaml" })
        {
            var resources = LoadXaml(theme);
            var foreground = Assert.IsType<SolidColorBrush>(resources["swdm-Warning500Brush"]);
            var background = Assert.IsType<SolidColorBrush>(resources["swdm-SurfaceCardBrush"]);
            Assert.True(Contrast(foreground.Color, background.Color) >= 4.5,
                $"Warning text on {theme} must meet normal-text contrast.");
        }
    }

    [WpfFact]
    public void Apply_RoundTrip_Preserves_Control_Dictionary_Styles_And_Dynamic_Template_Brushes()
    {
        var app = Application.Current ?? new Application();
        var original = app.Resources;
        var shutdownMode = app.ShutdownMode;
        Window? host = null;
        try
        {
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Resources = new ResourceDictionary();
            ResourceDictionary Pack(string name) => new()
            {
                Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{name}", UriKind.Absolute)
            };
            var common = Pack("Common.xaml");
            var controls = Pack("Controls.xaml");
            var accent = Pack("Accent.xaml");
            app.Resources.MergedDictionaries.Add(common);
            app.Resources.MergedDictionaries.Add(controls);
            app.Resources.MergedDictionaries.Add(accent);
            app.Resources.MergedDictionaries.Add(Pack("Light.xaml"));
            var buttonStyle = (Style)app.FindResource("swdm-ButtonStyle");
            var inputStyle = (Style)app.FindResource("swdm-InputStyle");
            var root = new StackPanel();
            var button = new Button { Content = "切换主题" };
            var input = new TextBox { Text = "主题输入" };
            button.SetResourceReference(FrameworkElement.StyleProperty, "swdm-ButtonStyle");
            input.SetResourceReference(FrameworkElement.StyleProperty, "swdm-InputStyle");
            root.Children.Add(button);
            root.Children.Add(input);
            host = new Window { Content = root };
            root.Measure(new Size(400, 120));
            root.Arrange(new Rect(0, 0, 400, 120));
            button.ApplyTemplate();
            input.ApplyTemplate();
            var buttonTemplate = button.Template;
            var inputTemplate = input.Template;
            Assert.NotNull(buttonTemplate);
            Assert.NotNull(inputTemplate);
            var service = new ThemeService();
            foreach (var theme in new[] { SwdmTheme.Light, SwdmTheme.Dark, SwdmTheme.Light })
            {
                service.Apply(theme);
                root.UpdateLayout();
                Assert.Contains(common, app.Resources.MergedDictionaries);
                Assert.Contains(controls, app.Resources.MergedDictionaries);
                Assert.Contains(accent, app.Resources.MergedDictionaries);
                Assert.Same(buttonStyle, app.FindResource("swdm-ButtonStyle"));
                Assert.Same(inputStyle, app.FindResource("swdm-InputStyle"));
                Assert.Same(buttonStyle, button.Style);
                Assert.Same(inputStyle, input.Style);
                Assert.Same(buttonTemplate, button.Template);
                Assert.Same(inputTemplate, input.Template);
                var buttonChrome = Assert.IsType<Border>(buttonTemplate.FindName("Chrome", button));
                var inputChrome = Assert.IsType<Border>(inputTemplate.FindName("Chrome", input));
                Assert.Equal(((SolidColorBrush)app.FindResource("swdm-TextPrimaryBrush")).Color,
                    Assert.IsAssignableFrom<SolidColorBrush>(button.Foreground).Color);
                Assert.Equal(((SolidColorBrush)app.FindResource("swdm-SurfaceRaisedBrush")).Color,
                    Assert.IsAssignableFrom<SolidColorBrush>(buttonChrome.Background).Color);
                Assert.Equal(((SolidColorBrush)app.FindResource("swdm-SurfaceInputBrush")).Color,
                    Assert.IsAssignableFrom<SolidColorBrush>(inputChrome.Background).Color);
                Assert.NotNull(inputTemplate.FindName("PART_ContentHost", input));
                button.IsEnabled = false;
                Assert.Equal(((SolidColorBrush)app.FindResource("swdm-SurfaceCardBrush")).Color,
                    Assert.IsAssignableFrom<SolidColorBrush>(buttonChrome.Background).Color);
                button.IsEnabled = true;
                Assert.Single(app.Resources.MergedDictionaries.Where(d => d.Source is not null
                    && (d.Source.OriginalString.EndsWith("/Light.xaml", StringComparison.OrdinalIgnoreCase)
                        || d.Source.OriginalString.EndsWith("/Dark.xaml", StringComparison.OrdinalIgnoreCase))));
            }
        }
        finally
        {
            host?.Close();
            app.Resources = original;
            app.ShutdownMode = shutdownMode;
        }
    }

    [WpfFact]
    public void Opt_In_Control_Styles_Load_In_Both_Themes_With_Input_And_Disabled_Button_Templates()
    {
        foreach (var theme in new[] { "Light.xaml", "Dark.xaml" })
        {
            var root = new StackPanel();
            root.Resources.MergedDictionaries.Add(LoadXaml("Common.xaml"));
            root.Resources.MergedDictionaries.Add(LoadXaml("Controls.xaml"));
            root.Resources.MergedDictionaries.Add(LoadXaml(theme));
            var button = new Button { Content = "检查更新", Style = (Style)root.FindResource("swdm-ButtonStyle") };
            var input = new TextBox { Text = "游戏名称", Style = (Style)root.FindResource("swdm-InputStyle") };
            root.Children.Add(button);
            root.Children.Add(input);
            root.Measure(new Size(400, 120));
            root.Arrange(new Rect(0, 0, 400, 120));
            button.ApplyTemplate();
            input.ApplyTemplate();
            var buttonTemplate = Assert.IsType<ControlTemplate>(button.Template);
            var inputTemplate = Assert.IsType<ControlTemplate>(input.Template);
            Assert.NotNull(buttonTemplate.FindName("Chrome", button));
            Assert.NotNull(inputTemplate.FindName("PART_ContentHost", input));
            Assert.Equal(((SolidColorBrush)root.FindResource("swdm-TextPrimaryBrush")).Color,
                Assert.IsAssignableFrom<SolidColorBrush>(button.Foreground).Color);
            Assert.NotNull(button.FocusVisualStyle);
            button.IsEnabled = false;
            var chrome = Assert.IsType<Border>(buttonTemplate.FindName("Chrome", button));
            Assert.Equal(((SolidColorBrush)root.FindResource("swdm-SurfaceCardBrush")).Color,
                Assert.IsAssignableFrom<SolidColorBrush>(chrome.Background).Color);
        }
    }

    [WpfFact]
    public void Disabled_Button_Glyph_Overrides_Local_OnAccent_Foreground()
    {
        foreach (var theme in new[] { "Light.xaml", "Dark.xaml" })
        foreach (var content in new[] { "应用并重启", "_应用并重启" })
        {
            var root = new StackPanel();
            root.Resources.MergedDictionaries.Add(LoadXaml("Common.xaml"));
            root.Resources.MergedDictionaries.Add(LoadXaml("Controls.xaml"));
            root.Resources.MergedDictionaries.Add(LoadXaml(theme));
            var button = new Button
            {
                Content = content,
                Style = (Style)root.FindResource("swdm-ButtonStyle"),
                Foreground = (Brush)root.FindResource("swdm-TextOnAccentBrush")
            };
            root.Children.Add(button);
            root.Measure(new Size(400, 100));
            root.Arrange(new Rect(0, 0, 400, 100));
            root.UpdateLayout();
            var presenter = Assert.IsType<ContentPresenter>(button.Template.FindName("Label", button));
            var glyphs = DescendantGlyphs(presenter).ToList();
            Assert.NotEmpty(glyphs);
            Assert.All(glyphs, glyph => Assert.Equal(
                ((SolidColorBrush)root.FindResource("swdm-TextOnAccentBrush")).Color,
                Assert.IsAssignableFrom<SolidColorBrush>(TextElement.GetForeground(glyph)).Color));
            button.IsEnabled = false;
            root.UpdateLayout();
            Assert.All(glyphs, glyph => Assert.Equal(
                ((SolidColorBrush)root.FindResource("swdm-TextSecondaryBrush")).Color,
                Assert.IsAssignableFrom<SolidColorBrush>(TextElement.GetForeground(glyph)).Color));
            Assert.Equal(1d, button.Opacity);
            Assert.Equal(((SolidColorBrush)root.FindResource("swdm-TextOnAccentBrush")).Color,
                Assert.IsAssignableFrom<SolidColorBrush>(button.Foreground).Color);
        }
    }

    private static IEnumerable<DependencyObject> DescendantGlyphs(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is AccessText or TextBlock) yield return child;
            foreach (var glyph in DescendantGlyphs(child)) yield return glyph;
        }
    }

    [WpfFact]
    public void Light_And_Dark_Have_Identical_Key_Sets()
    {
        var light = LoadXaml("Light.xaml");
        var dark = LoadXaml("Dark.xaml");
        Assert.Equal(KeyNames(light), KeyNames(dark));
    }

    [WpfFact]
    public void All_Keys_Have_Swdm_Prefix()
    {
        foreach (var name in new[] { "Light.xaml", "Dark.xaml", "Accent.xaml", "Common.xaml", "Controls.xaml" })
        {
            var dict = LoadXaml(name);
            Assert.All(dict.Keys.Cast<string>(),
                key => Assert.StartsWith("swdm-", key));
        }
    }

    [WpfFact]
    public void Color_Tokens_Pair_Color_And_Brush()
    {
        // 双资源律（t2 §1.2）：每个颜色令牌 = Color + SolidColorBrush 同源
        foreach (var name in new[] { "Light.xaml", "Dark.xaml" })
        {
            var dict = LoadXaml(name);
            var colorKeys = dict.Keys.Cast<string>()
                .Where(k => k.EndsWith("Color", System.StringComparison.Ordinal)).ToList();
            Assert.NotEmpty(colorKeys);
            foreach (var colorKey in colorKeys)
            {
                var brushKey = colorKey[..^5] + "Brush"; // XxxColor → XxxBrush
                Assert.Contains(brushKey, dict.Keys.Cast<string>());
                var color = Assert.IsType<Color>(dict[colorKey]);
                var brush = Assert.IsAssignableFrom<SolidColorBrush>(dict[brushKey]);
                Assert.Equal(color, brush.Color);
            }
        }
    }

    [WpfFact]
    public void Common_Has_Motion_And_Geometry_Scalars()
    {
        var common = LoadXaml("Common.xaml");
        // t2 §5 数值速查表：PCL2 实测动画时长/几何
        Assert.Contains("swdm-MotionColor", common.Keys.Cast<string>());      // 90ms
        Assert.Contains("swdm-MotionFast", common.Keys.Cast<string>());       // 150ms
        Assert.Contains("swdm-MotionSlow", common.Keys.Cast<string>());       // 250ms
        Assert.Contains("swdm-MotionBase", common.Keys.Cast<string>());       // 200ms
        Assert.Contains("swdm-MotionButtonIn", common.Keys.Cast<string>());   // 100ms
        Assert.Contains("swdm-MotionButtonOut", common.Keys.Cast<string>());  // 200ms
        Assert.Contains("swdm-RadiusSm", common.Keys.Cast<string>());         // 5
        Assert.Contains("swdm-CardCollapsedHeight", common.Keys.Cast<string>()); // 40
        Assert.Contains("swdm-ShadowOpacityIdle", common.Keys.Cast<string>());   // 0.07
        Assert.Contains("swdm-ShadowOpacityHover", common.Keys.Cast<string>());  // 0.4
    }

    [WpfFact]
    public void Accent_Dictionary_Has_Neutral_Shadow()
    {
        var accent = LoadXaml("Accent.xaml");
        Assert.Contains("swdm-NeutralShadowColor", accent.Keys.Cast<string>());
        Assert.Contains("swdm-NeutralShadowBrush", accent.Keys.Cast<string>());
    }

    [WpfFact]
    public void Console_Palettes_Use_Blue_Accent_And_Keep_Reading_Text_Opaque()
    {
        var dark = LoadXaml("Dark.xaml");
        var light = LoadXaml("Light.xaml");
        // New user direction supersedes the former mint palette. Verify material semantics as well as anchors.
        Assert.Equal(Color.FromRgb(0x06, 0x0B, 0x16), (Color)dark["swdm-SurfaceCanvasColor"]);
        Assert.Equal(Color.FromRgb(0x5B, 0xD7, 0xFF), (Color)dark["swdm-Accent500Color"]);
        Assert.Equal(dark["swdm-Accent500Color"], light["swdm-Accent500Color"]);
        var lightCanvas = (Color)light["swdm-SurfaceCanvasColor"];
        Assert.True(lightCanvas.B > lightCanvas.R && lightCanvas.R > 220);
        foreach (var palette in new[] { dark, light })
        {
            Assert.InRange(((Color)palette["swdm-GlassPanelColor"]).A, (byte)1, (byte)254);
            Assert.InRange(((Color)palette["swdm-GlassReadingColor"]).A, (byte)235, byte.MaxValue);
            foreach (var role in new[] { "TextPrimary", "TextSecondary", "TextTertiary", "TextOnAccent" })
                Assert.Equal(byte.MaxValue, ((Color)palette[$"swdm-{role}Color"]).A);
            var front = (SolidColorBrush)palette["swdm-SphereFrontLineBrush"];
            var back = (SolidColorBrush)palette["swdm-SphereBackLineBrush"];
            Assert.True(front.Color.A > back.Color.A && back.Color.A > 0);
            var edge = Assert.IsType<LinearGradientBrush>(palette["swdm-GlassEdgeBrush"]);
            Assert.True(edge.GradientStops.Count >= 2);
            Assert.NotEqual(edge.GradientStops[0].Color, edge.GradientStops[^1].Color);
        }
    }

    [WpfFact]
    public void Glass_Reading_Contrast_Is_Measured_After_Compositing_On_The_Scene()
    {
        foreach (var name in new[] { "Dark.xaml", "Light.xaml" })
        {
            var palette = LoadXaml(name);
            var canvas = (Color)palette["swdm-SurfaceCanvasColor"];
            var glow = Assert.IsType<RadialGradientBrush>(palette["swdm-SceneGlowBrush"]);
            foreach (var scene in new[] { canvas, Composite(glow.GradientStops[0].Color, canvas) })
            foreach (var material in new[] { "GlassPanel", "GlassReading", "SurfaceRaised", "SurfaceInput" })
            {
                var background = Composite((Color)palette[$"swdm-{material}Color"], scene);
                foreach (var text in new[] { "TextPrimary", "TextSecondary" })
                    Assert.True(Contrast((Color)palette[$"swdm-{text}Color"], background) >= 4.5,
                        $"{name}: {text} on composited {material}");
            }
        }
    }

    [WpfFact]
    public void Contrast_Ratios_Meet_Wcag_Baseline()
    {
        // t2 §1.2 无障碍基线：正文 ≥4.5:1（大字/图标 ≥3:1）
        var dark = LoadXaml("Dark.xaml");
        var light = LoadXaml("Light.xaml");

        // 正文/元信息/链接/强调上文本 对其落点背景
        Assert.True(Contrast((Color)dark["swdm-TextPrimaryColor"], (Color)dark["swdm-SurfaceCanvasColor"]) >= 4.5);
        Assert.True(Contrast((Color)dark["swdm-TextSecondaryColor"], (Color)dark["swdm-SurfaceCardColor"]) >= 4.5);
        Assert.True(Contrast((Color)dark["swdm-TextOnAccentColor"], (Color)dark["swdm-Accent500Color"]) >= 4.5);
        Assert.True(Contrast((Color)dark["swdm-LinkDefaultColor"], (Color)dark["swdm-SurfaceCardColor"]) >= 3);

        Assert.True(Contrast((Color)light["swdm-TextPrimaryColor"], (Color)light["swdm-SurfaceCardColor"]) >= 4.5);
        Assert.True(Contrast((Color)light["swdm-TextSecondaryColor"], (Color)light["swdm-SurfaceCardColor"]) >= 4.5);
        Assert.True(Contrast((Color)light["swdm-TextOnAccentColor"], (Color)light["swdm-Accent500Color"]) >= 4.5);
        // 浅色链接深化至 ≥4.5:1（#66C0F4 白底仅 2.4:1 不可用——t2 §1.2 明示）
        Assert.True(Contrast((Color)light["swdm-LinkDefaultColor"], (Color)light["swdm-SurfaceCardColor"]) >= 4.5);
    }

    [WpfFact]
    public void Accent_Override_Wins_Merged_Last()
    {
        // 换 Accent.xaml 即换皮机制证据：MergedDictionaries 后者覆盖先者
        // （ThemeService 换主题条目同理；App.xaml 合并顺序 Common → Accent → 主题）
        var accentA = LoadXaml("Accent.xaml");
        var accentB = new ResourceDictionary
        {
            ["swdm-NeutralShadowColor"] = Color.FromRgb(0x11, 0x22, 0x33)
        };
        var merged = new ResourceDictionary();
        merged.MergedDictionaries.Add(accentA);
        merged.MergedDictionaries.Add(accentB); // 后者胜
        Assert.Equal(Color.FromRgb(0x11, 0x22, 0x33), (Color)merged["swdm-NeutralShadowColor"]);
    }

    internal static Color Composite(Color foreground, Color background)
    {
        var alpha = foreground.A / 255d;
        byte Channel(byte front, byte back) => (byte)Math.Round(front * alpha + back * (1 - alpha));
        return Color.FromRgb(Channel(foreground.R, background.R), Channel(foreground.G, background.G), Channel(foreground.B, background.B));
    }

    /// <summary>WCAG 相对亮度对比比（t2 §1.5 纯逻辑计算函数）。</summary>
    internal static double Contrast(Color fg, Color bg)
    {
        static double Luminance(Color c)
        {
            static double Chan(double v)
            {
                v /= 255.0;
                return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Chan(c.R) + 0.7152 * Chan(c.G) + 0.0722 * Chan(c.B);
        }
        var l1 = Luminance(fg);
        var l2 = Luminance(bg);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }
}
