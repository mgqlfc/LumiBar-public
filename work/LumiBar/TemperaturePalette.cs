using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace LumiBar;

internal static class TemperaturePalette
{
    // Evenly spaced sRGB samples of the shared, perceptual cold-to-warm ramp.
    private static readonly uint[] Colors =
    [
        0x4799FF, 0x6B97FD, 0x8596F9, 0x9995F2, 0xAA96EA,
        0xD58ED6, 0xF48BB1, 0xFF9585, 0xFFA54F
    ];

    internal static double Position(double temperature, double minimum, double maximum)
    {
        var span = maximum - minimum;
        return span > 0 && double.IsFinite(span) && double.IsFinite(temperature)
            ? Math.Clamp((temperature - minimum) / span, 0, 1) : .5;
    }

    internal static Color At(double position, byte alpha = 255)
    {
        var scaled = position * (Colors.Length - 1);
        var index = Math.Min((int)scaled, Colors.Length - 2);
        var fraction = scaled - index;
        var start = Colors[index];
        var end = Colors[index + 1];
        byte Channel(int shift)
        {
            var from = (int)((start >> shift) & 255);
            var to = (int)((end >> shift) & 255);
            return (byte)Math.Round(from + (to - from) * fraction);
        }

        return Color.FromArgb(alpha, Channel(16), Channel(8), Channel(0));
    }

    // Preserve the original ramp's stops when sampling a smaller interval, including descending chart segments.
    internal static IEnumerable<(double Offset, Color Color)> Stops(double start, double end)
    {
        yield return (0, At(start));
        if (start != end)
        {
            var count = Colors.Length - 1;
            for (var i = 1; i < count; i++)
            {
                var stop = (start < end ? i : count - i) / (double)count;
                var offset = (stop - start) / (end - start);
                if (offset is > 0 and < 1)
                    yield return (offset, At(stop));
            }
        }
        yield return (1, At(end));
    }

    internal static Brush Range(double start, double end)
    {
        if (start == end) return Ui.Brush(At(start));

        var brush = new LinearGradientBrush { StartPoint = new(0, .5), EndPoint = new(1, .5) };
        foreach (var stop in Stops(start, end))
            brush.GradientStops.Add(new GradientStop { Offset = stop.Offset, Color = stop.Color });
        return brush;
    }

    internal static Grid RangeTrack(double low, double high, double minimum, double maximum, Color background)
    {
        var track = new Grid
        {
            Height = 5,
            VerticalAlignment = VerticalAlignment.Center,
            CornerRadius = new CornerRadius(3),
            Background = Ui.Brush(background)
        };
        if (!double.IsFinite(low) || !double.IsFinite(high) || high < low) return track;

        var start = Position(low, minimum, maximum);
        var end = Position(high, minimum, maximum);
        var canvas = new Canvas { IsHitTestVisible = false };
        var fill = new Border { Height = 5, CornerRadius = new CornerRadius(3), Background = Range(start, end) };
        canvas.Children.Add(fill);
        track.Children.Add(canvas);
        canvas.SizeChanged += (_, args) =>
        {
            var width = args.NewSize.Width;
            var length = Math.Min(width, Math.Max(4, (end - start) * width));
            fill.Width = length;
            Canvas.SetLeft(fill, Math.Clamp((start + end) * width / 2 - length / 2, 0, width - length));
        };
        return track;
    }
}
