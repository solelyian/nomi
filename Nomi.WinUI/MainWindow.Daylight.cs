using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Nomi;

public sealed partial class MainWindow
{
    private RadialGradientBrush? sun, sunLow;

    private static (Color Colour, double At) Sky(double share)
    {
        var stops = Tokens.Daylight;
        var i = 0;
        while (i < stops.Length - 2 && share > stops[i + 1].At) i++;
        var (a, b) = (stops[i], stops[i + 1]);
        var t = Math.Clamp((share - a.At) / (b.At - a.At), 0, 1);
        byte Mix(byte from, byte to) => (byte)Math.Round(from + (to - from) * t);
        var alpha = a.A + (b.A - a.A) * t;
        return (Color.FromArgb((byte)Math.Round(alpha * 255), Mix(a.R, b.R), Mix(a.G, b.G), Mix(a.B, b.B)), Math.Clamp(share, 0, 1));
    }

    private void UpdateDaylight()
    {
        if (HighContrast)
        {
            HaloWarm.Visibility = HaloLow.Visibility = Visibility.Collapsed;
            return;
        }
        HaloWarm.Visibility = HaloLow.Visibility = Visibility.Visible;
        var day = profile.Day;
        var span = (day.End - day.Start).TotalMinutes;
        var share = span <= 0 ? 0.4 : (Now.TimeOfDay - day.Start).TotalMinutes / span;
        var (colour, at) = Sky(share);
        if (Root.ActualTheme == ElementTheme.Dark) colour.A = (byte)Math.Round(colour.A * Tokens.DaylightDark);
        var width = Root.ActualWidth > 0 ? Root.ActualWidth : 1280;
        var height = Root.ActualHeight > 0 ? Root.ActualHeight : 800;
        sun ??= Glow(HaloWarm);
        sunLow ??= Glow(HaloLow);
        Paint(sun, colour, 1);
        Paint(sunLow, colour, 0.35);
        Place(HaloWarm, at * width, -0.12 * height, 0.49 * width, 0.385 * height);
        Place(HaloLow, (1 - at) * width, 1.15 * height, 0.28 * width, 0.28 * height);
    }

    private static RadialGradientBrush Glow(Microsoft.UI.Xaml.Shapes.Ellipse halo)
    {
        var brush = new RadialGradientBrush();
        brush.GradientStops.Add(new GradientStop { Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Offset = 1 });
        halo.Fill = brush;
        return brush;
    }

    private static void Paint(RadialGradientBrush brush, Color colour, double strength)
    {
        brush.GradientStops[0].Color = Color.FromArgb((byte)Math.Round(colour.A * strength), colour.R, colour.G, colour.B);
        brush.GradientStops[1].Color = Color.FromArgb(0, colour.R, colour.G, colour.B);
    }

    private static void Place(FrameworkElement halo, double x, double y, double radiusX, double radiusY)
    {
        halo.Width = radiusX * 2;
        halo.Height = radiusY * 2;
        halo.Margin = new Thickness(x - radiusX, y - radiusY, 0, 0);
    }
}
