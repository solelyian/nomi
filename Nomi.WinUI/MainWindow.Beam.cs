using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Hosting;
using Windows.UI;

namespace Nomi;

public sealed partial class MainWindow
{
    private Border? beam;
    private Border? railVeil;
    private CompositionColorGradientStop[] beamStops = [];
    private SpriteVisual[] beamParts = [];
    private CompositionRadialGradientBrush[] beamBrushes = [];

    // Le faisceau: during a watched call the focus area darkens around the shared window, and the rail dims.
    private void UpdateBeam()
    {
        var grid = callGrid;
        var on = view == "focus" && focusScreen == "call" && focusState == "watching" && !HighContrast
            && grid is { ActualWidth: > 0, ActualHeight: > 0 } && grid.XamlRoot is not null && Root.ActualWidth > 0 && Root.ActualHeight > 0;
        if (beam is null || railVeil is null)
        {
            if (!on) return;
            var host = new Grid();
            beam = Veil(new SolidColorBrush(Colors.Transparent));
            beam.Child = host;
            var compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
            var container = compositor.CreateContainerVisual();
            container.RelativeSizeAdjustment = Vector2.One;
            var stops = new List<CompositionColorGradientStop>();
            beamParts = new SpriteVisual[5];
            beamBrushes = new CompositionRadialGradientBrush[5];
            for (var part = 0; part < 5; part++)
            {
                var gradient = compositor.CreateRadialGradientBrush();
                gradient.MappingMode = CompositionMappingMode.Absolute;
                foreach (var offset in new[] { 0f, (float)Tokens.BeamInner, 1f })
                {
                    var stop = compositor.CreateColorGradientStop(offset, Colors.Transparent);
                    gradient.ColorStops.Add(stop);
                    stops.Add(stop);
                }
                beamBrushes[part] = gradient;
                beamParts[part] = compositor.CreateSpriteVisual();
                beamParts[part].Brush = gradient;
                container.Children.InsertAtTop(beamParts[part]);
            }
            beamParts[4].Opacity = 1 - GlassAlpha;
            beamStops = [.. stops];
            ElementCompositionPreview.SetElementChildVisual(host, container);
            railVeil = Veil(new SolidColorBrush(Color.FromArgb(41, 0, 0, 0)));
        }
        foreach (var veil in new[] { beam, railVeil })
            veil.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromMilliseconds(motion ? Tokens.BeamFadeMs : 1) };
        if (on)
        {
            var shade = ((SolidColorBrush)Palette("NomiBeam")).Color;
            var clear = Color.FromArgb(0, shade.R, shade.G, shade.B);
            for (var stop = 0; stop < beamStops.Length; stop++) beamStops[stop].Color = stop % 3 == 2 ? shade : clear;
            var pad = tier.Pad;
            var box = grid!.TransformToVisual(Root).TransformBounds(new Rect(0, 0, grid.ActualWidth, grid.ActualHeight));
            beam.Margin = new Thickness(Math.Max(0, box.X - pad), Math.Max(0, box.Y - pad), 0, 0);
            beam.Width = box.Width + 2 * pad;
            beam.Height = Math.Max(0, Math.Min(box.Height + pad + 110, Root.ActualHeight - beam.Margin.Top));
            CutBeam(beam.Margin, beam.Width, beam.Height);
            var rail = Sidebar.TransformToVisual(Root).TransformBounds(new Rect(0, 0, Sidebar.ActualWidth, Sidebar.ActualHeight));
            railVeil.Margin = new Thickness(rail.X, rail.Y, 0, 0);
            railVeil.Width = rail.Width;
            railVeil.Height = rail.Height;
        }
        beam.Opacity = railVeil.Opacity = on ? 1 : 0;
    }

    private const float GlassAlpha = 0.62f;

    // The call card is glass above the faisceau, as in the demo: the veil is drawn around it, and only through the glass on it.
    private void CutBeam(Thickness at, double width, double height)
    {
        var hole = new Rect(width, height, 0, 0);
        if (callCard is { ActualWidth: > 0, ActualHeight: > 0 } card && card.XamlRoot is not null)
        {
            var box = card.TransformToVisual(Root).TransformBounds(new Rect(0, 0, card.ActualWidth, card.ActualHeight));
            hole = new Rect(box.X - at.Left, box.Y - at.Top, box.Width, box.Height);
        }
        Rect[] parts =
        [
            new(0, 0, width, Math.Max(0, hole.Y)),
            new(0, hole.Bottom, width, Math.Max(0, height - hole.Bottom)),
            new(0, hole.Y, Math.Max(0, hole.X), hole.Height),
            new(hole.Right, hole.Y, Math.Max(0, width - hole.Right), hole.Height),
            hole
        ];
        for (var part = 0; part < beamParts.Length; part++)
        {
            var piece = parts[part];
            beamParts[part].Offset = new Vector3((float)piece.X, (float)piece.Y, 0);
            beamParts[part].Size = new Vector2((float)piece.Width, (float)piece.Height);
            beamBrushes[part].EllipseCenter = new Vector2((float)(width * 0.36 - piece.X), (float)(height * 0.52 - piece.Y));
            beamBrushes[part].EllipseRadius = new Vector2((float)(width * 0.7), (float)(height * 0.8));
        }
    }

    private Border Veil(Brush background)
    {
        var veil = new Border { Background = background, IsHitTestVisible = false, Opacity = 0, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        Grid.SetRowSpan(veil, 2);
        Canvas.SetZIndex(veil, 150);
        AutomationProperties.SetAccessibilityView(veil, AccessibilityView.Raw);
        Root.Children.Add(veil);
        return veil;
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
