using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Nomi;

public sealed partial class MainWindow
{
    private RadialGradientBrush? sun;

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
            HaloWarm.Visibility = Visibility.Collapsed;
            return;
        }
        HaloWarm.Visibility = Visibility.Visible;
        var day = profile.Day;
        var span = (day.End - day.Start).TotalMinutes;
        var share = span <= 0 ? 0.4 : (Now.TimeOfDay - day.Start).TotalMinutes / span;
        var (colour, at) = Sky(share);
        if (Root.ActualTheme == ElementTheme.Dark) colour.A = (byte)Math.Round(colour.A * Tokens.DaylightDark);
        if (sun is null)
        {
            sun = new RadialGradientBrush();
            sun.GradientStops.Add(new GradientStop { Offset = 0 });
            sun.GradientStops.Add(new GradientStop { Offset = 1 });
            HaloWarm.Fill = sun;
        }
        sun.GradientStops[0].Color = colour;
        sun.GradientStops[1].Color = Color.FromArgb(0, colour.R, colour.G, colour.B);
        var width = Root.ActualWidth > 0 ? Root.ActualWidth : 1280;
        HaloWarm.Margin = new Thickness(at * width - HaloWarm.Width / 2, -260, 0, 0);
    }
}
