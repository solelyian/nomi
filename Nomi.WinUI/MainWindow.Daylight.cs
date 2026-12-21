using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Nomi;

public sealed partial class MainWindow
{
    private CompositionColorGradientStop[]? sun, sunLow;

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

    // A composition gradient: it is drawn even where XAML gradient brushes fall back to a flat colour.
    private static CompositionColorGradientStop[] Glow(Grid halo)
    {
        var compositor = ElementCompositionPreview.GetElementVisual(halo).Compositor;
        var brush = compositor.CreateRadialGradientBrush();
        brush.MappingMode = CompositionMappingMode.Relative;
        brush.EllipseCenter = new Vector2(0.5f, 0.5f);
        brush.EllipseRadius = new Vector2(0.5f, 0.5f);
        CompositionColorGradientStop[] stops = [compositor.CreateColorGradientStop(0, Colors.Transparent), compositor.CreateColorGradientStop(1, Colors.Transparent)];
        foreach (var stop in stops) brush.ColorStops.Add(stop);
        var sprite = compositor.CreateSpriteVisual();
        sprite.Brush = brush;
        sprite.RelativeSizeAdjustment = Vector2.One;
        ElementCompositionPreview.SetElementChildVisual(halo, sprite);
        return stops;
    }

    private static void Paint(CompositionColorGradientStop[] stops, Color colour, double strength)
    {
        stops[0].Color = Color.FromArgb((byte)Math.Round(colour.A * strength), colour.R, colour.G, colour.B);
        stops[1].Color = Color.FromArgb(0, colour.R, colour.G, colour.B);
    }

    private static void Place(FrameworkElement halo, double x, double y, double radiusX, double radiusY)
    {
        halo.Width = radiusX * 2;
        halo.Height = radiusY * 2;
        halo.Margin = new Thickness(x - radiusX, y - radiusY, 0, 0);
    }
}
