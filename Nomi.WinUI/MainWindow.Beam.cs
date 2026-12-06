using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using Windows.UI;

namespace Nomi;

public sealed partial class MainWindow
{
    private Border? beam;
    private RadialGradientBrush? beamBrush;

    // Le faisceau: during a watched call everything around the call darkens.
    private void UpdateBeam()
    {
        var grid = callGrid;
        var on = view == "focus" && focusScreen == "call" && focusState == "watching" && !HighContrast
            && grid is { ActualWidth: > 0, ActualHeight: > 0 } && grid.XamlRoot is not null && Root.ActualWidth > 0 && Root.ActualHeight > 0;
        if (beam is null)
        {
            if (!on) return;
            beamBrush = new RadialGradientBrush { MappingMode = BrushMappingMode.RelativeToBoundingBox };
            foreach (var offset in new[] { 0, Tokens.BeamInner, 1 }) beamBrush.GradientStops.Add(new GradientStop { Offset = offset });
            beam = new Border { Background = beamBrush, IsHitTestVisible = false, Opacity = 0 };
            Grid.SetRowSpan(beam, 2);
            Canvas.SetZIndex(beam, 150);
            AutomationProperties.SetAccessibilityView(beam, AccessibilityView.Raw);
            Root.Children.Add(beam);
        }
        beam.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromMilliseconds(motion ? Tokens.BeamFadeMs : 1) };
        if (on)
        {
            var veil = ((SolidColorBrush)Palette("NomiBeam")).Color;
            var clear = Color.FromArgb(0, veil.R, veil.G, veil.B);
            beamBrush!.GradientStops[0].Color = clear;
            beamBrush.GradientStops[1].Color = clear;
            beamBrush.GradientStops[2].Color = veil;
            var box = grid!.TransformToVisual(Root).TransformBounds(new Rect(0, 0, grid.ActualWidth, grid.ActualHeight));
            var center = new Point((box.X + box.Width / 2) / Root.ActualWidth, (box.Y + box.Height / 2) / Root.ActualHeight);
            beamBrush.Center = center;
            beamBrush.GradientOrigin = center;
            beamBrush.RadiusX = box.Width / Root.ActualWidth * 0.78;
            beamBrush.RadiusY = box.Height / Root.ActualHeight * 0.85;
        }
        beam.Opacity = on ? 1 : 0;
    }

    // Un galet qui repart: an ignored proposal slides away before the view refreshes.
    private void Depart(UIElement element, Action then)
    {
        if (!motion)
        {
            then();
            return;
        }
        var transform = new TranslateTransform();
        element.RenderTransform = transform;
        element.IsHitTestVisible = false;
        var story = new Storyboard();
        story.Children.Add(Animate(element, "Opacity", 1, 0, 380));
        story.Children.Add(Animate(transform, "X", 0, 60, 380));
        story.Completed += (_, _) => then();
        story.Begin();
    }
}
