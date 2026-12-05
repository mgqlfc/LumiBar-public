using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace LumiBar;

internal sealed class DesktopGlassMaterial
{
    internal Border Wash { get; } = new() { IsHitTestVisible = false, Opacity = 0 };
    internal Border Glow { get; } = new() { IsHitTestVisible = false };
    internal GlassDither Dither { get; } = new(followElementTheme: false);
    private readonly bool _supportsAcrylic = DesktopAcrylicController.IsSupported();
    private (bool Dark, Color Accent)? _glowStyle;

    internal void Attach(Grid root)
    {
        root.Children.Insert(0, Wash);
        root.Children.Insert(1, Glow);
        root.Children.Insert(2, Dither);
    }

    internal void Refresh(ElementTheme theme, double density, Color accent)
    {
        var dark = theme == ElementTheme.Dark;
        var highContrast = AccessibilityMode.HighContrast;
        var color = highContrast ? new UISettings().GetColorValue(UIColorType.Background)
            : dark ? ColorHelper.FromArgb(255, 22, 27, 43) : Colors.White;
        if (Wash.Background is not SolidColorBrush brush || brush.Color != color)
            Wash.Background = Ui.Brush(color);

        var opacity = highContrast || !_supportsAcrylic ? 1 : GlassDensity.WashOpacity(density, !dark) * .72;
        if (Math.Abs(Wash.Opacity - opacity) > .001)
            Wash.Opacity = opacity;

        var decorations = highContrast ? Visibility.Collapsed : Visibility.Visible;
        Dither.Visibility = Glow.Visibility = decorations;
        // Use the same resolved window theme for the wash and texture. The
        // dither is a sibling of the lyric content and can inherit another theme.
        if (!highContrast && _glowStyle != (dark, accent))
        {
            _glowStyle = (dark, accent);
            Dither.Opacity = dark ? .65 : .18;
            Glow.Background = Gradient(accent, dark ? (byte)20 : (byte)13);
        }
    }

    internal static LinearGradientBrush Gradient(Color color, byte opacity) => new()
    {
        StartPoint = new(0, 0),
        EndPoint = new(1, .82),
        GradientStops =
        {
            new GradientStop { Color = ColorHelper.FromArgb(opacity, color.R, color.G, color.B) },
            new GradientStop { Color = ColorHelper.FromArgb(0, color.R, color.G, color.B), Offset = .8 }
        }
    };
}
