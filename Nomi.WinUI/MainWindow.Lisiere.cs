using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace Nomi;

// Clairière materials: Mica Alt behind matte content, one glass for commands lit by the
// pointer, and the lisière, the window edge that shows what Nomi is doing.
public sealed partial class MainWindow
{
    private readonly Grid lisiere = new() { IsHitTestVisible = false, Opacity = 0 };
    private readonly Grid lisiereGlow = new() { IsHitTestVisible = false };
    private readonly Border lisiereLine = new() { BorderThickness = new Thickness(Tokens.LisiereThickness), CornerRadius = new CornerRadius(Tokens.RadiusInner), IsHitTestVisible = false };
    private readonly Rectangle[] lisiereEdges = new Rectangle[4];
    private string lisiereState = "";
    private bool nomiFailed, nomiProposing, nomiVerified;
    private DispatcherQueueTimer? lisiereHold;
    private Storyboard? breathe;

    private static readonly Windows.UI.ViewManagement.AccessibilitySettings accessibility = new();
    private static bool HighContrast => accessibility.HighContrast;

    private void SetUpMaterials()
    {
        if (MicaController.IsSupported() && !HighContrast) SystemBackdrop = new MicaBackdrop { Kind = MicaKind.BaseAlt };
        for (var i = 0; i < 4; i++)
        {
            var edge = new Rectangle { IsHitTestVisible = false };
            if (i % 2 == 0)
            {
                edge.Height = Tokens.LisiereGlow;
                edge.VerticalAlignment = i == 0 ? VerticalAlignment.Top : VerticalAlignment.Bottom;
            }
            else
            {
                edge.Width = Tokens.LisiereGlow;
                edge.HorizontalAlignment = i == 1 ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            }
            lisiereEdges[i] = edge;
            lisiereGlow.Children.Add(edge);
        }
        lisiere.Children.Add(lisiereGlow);
        lisiere.Children.Add(lisiereLine);
        lisiere.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromMilliseconds(Tokens.SettleSpring.DurationMs) };
        Grid.SetRowSpan(lisiere, 2);
        Canvas.SetZIndex(lisiere, 200);
        AutomationProperties.SetAccessibilityView(lisiere, AccessibilityView.Raw);
        Root.Children.Add(lisiere);
        lisiereHold = DispatcherQueue.CreateTimer();
        lisiereHold.IsRepeating = false;
        lisiereHold.Interval = TimeSpan.FromMilliseconds(Tokens.LisiereHoldMs);
        lisiereHold.Tick += (timer, _) =>
        {
            timer.Stop();
            nomiVerified = false;
            UpdateLisiere();
        };
        foreach (var element in new FrameworkElement[] { CommandButton, ChatBar, Composer, Toast, PaletteCard, Aside }) Lit(element);
    }

    private void FlashVerified()
    {
        nomiVerified = true;
        UpdateLisiere();
        lisiereHold?.Stop();
        lisiereHold?.Start();
    }

    private void UpdatePresence()
    {
        var state = lisiereState.Length == 0 ? "rest" : lisiereState;
        PresenceText.Text = T(state switch
        {
            "thinking" => "presenceThinking",
            "proposing" => "presenceProposing",
            "verified" => "presenceVerified",
            "error" => "presenceError",
            _ => "presenceRest"
        });
        PresenceDot.Fill = Palette(state switch { "thinking" or "proposing" => "NomiLumiere", "verified" => "NomiSage", "error" => "NomiSand", _ => "NomiInk3" });
        AutomationProperties.SetName(PresencePill, PresenceText.Text);
        AutomationProperties.SetLiveSetting(PresencePill, AutomationLiveSetting.Polite);
    }

    private void UpdateLisiere()
    {
        var thinking = generation is not null || nomiRun is not null || callActivity == "thinking";
        var state = nomiVerified ? "verified" : thinking ? "thinking" : nomiFailed ? "error" : nomiProposing ? "proposing" : "rest";
        if (state == lisiereState) return;
        lisiereState = state;
        if (state == "proposing") Chime("proposition");
        UpdatePresence();
        breathe?.Stop();
        breathe = null;
        if (state == "rest")
        {
            lisiere.Opacity = 0;
            return;
        }
        var contrast = HighContrast;
        var colour = contrast
            ? (Color)Application.Current.Resources["SystemColorHighlightColor"]
            : ((SolidColorBrush)Palette(state switch { "verified" => "NomiSage", "error" => "NomiSand", _ => "NomiLumiere" })).Color;
        Color Alpha(double share) => Color.FromArgb((byte)(colour.A * share), colour.R, colour.G, colour.B);
        LinearGradientBrush Fade(Windows.Foundation.Point from, Windows.Foundation.Point to, double start, double end, double stop = 1) => new()
        {
            StartPoint = from,
            EndPoint = to,
            GradientStops = { new GradientStop { Color = Alpha(start), Offset = 0 }, new GradientStop { Color = Alpha(end), Offset = stop } }
        };
        lisiereLine.BorderBrush = state == "proposing" && !contrast ? Fade(new(0, 1), new(0, 0), 1, 0, 0.6) : new SolidColorBrush(colour);
        var inward = new (Windows.Foundation.Point From, Windows.Foundation.Point To)[] { (new(0, 0), new(0, 1)), (new(1, 0), new(0, 0)), (new(0, 1), new(0, 0)), (new(0, 0), new(1, 0)) };
        for (var i = 0; i < 4; i++)
        {
            lisiereEdges[i].Fill = Fade(inward[i].From, inward[i].To, 0.55, 0);
            lisiereEdges[i].Opacity = state == "proposing" && i != 2 ? 0.25 : 1;
        }
        lisiereGlow.Opacity = contrast ? 0 : 0.8;
        lisiere.Opacity = state switch
        {
            "thinking" => Tokens.LisiereThinking,
            "proposing" => Tokens.LisiereProposing,
            "verified" => Tokens.LisiereVerified,
            _ => Tokens.LisiereError
        };
        if (state != "thinking" || !motion || contrast) return;
        var animation = new DoubleAnimation
        {
            From = 0.35,
            To = 0.85,
            Duration = new Duration(TimeSpan.FromMilliseconds(Tokens.LisiereBreatheMs / 2.0)),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(animation, lisiereGlow);
        Storyboard.SetTargetProperty(animation, "Opacity");
        breathe = new Storyboard();
        breathe.Children.Add(animation);
        breathe.Begin();
    }

    // A soft highlight that follows the pointer across a glass surface, clipped to its corners.
    private void Lit(FrameworkElement element)
    {
        var brush = Compositor.CreateRadialGradientBrush();
        brush.MappingMode = CompositionMappingMode.Absolute;
        brush.EllipseRadius = new Vector2(Tokens.LightRadius);
        brush.ColorStops.Add(Compositor.CreateColorGradientStop(0, Colors.White));
        brush.ColorStops.Add(Compositor.CreateColorGradientStop(1, Color.FromArgb(0, 255, 255, 255)));
        var geometry = Compositor.CreateRoundedRectangleGeometry();
        var sprite = Compositor.CreateSpriteVisual();
        sprite.Brush = brush;
        sprite.Opacity = 0;
        sprite.Clip = Compositor.CreateGeometricClip(geometry);
        ElementCompositionPreview.SetElementChildVisual(element, sprite);
        element.SizeChanged += (_, _) =>
        {
            var size = new Vector2((float)element.ActualWidth, (float)element.ActualHeight);
            sprite.Size = geometry.Size = size;
            var corner = element switch { Control control => control.CornerRadius.TopLeft, Border border => border.CornerRadius.TopLeft, _ => 0 };
            geometry.CornerRadius = new Vector2((float)corner);
        };
        var shown = 0f;
        void Fade(float to)
        {
            sprite.StartAnimation("Opacity", ScalarSpring(shown, to, to > 0 ? Tokens.SettleSpring : Tokens.ReleaseSpring));
            shown = to;
        }
        void Move(PointerRoutedEventArgs e)
        {
            var at = e.GetCurrentPoint(element).Position;
            brush.EllipseCenter = new Vector2((float)at.X, (float)at.Y);
        }
        element.AddHandler(UIElement.PointerEnteredEvent, new PointerEventHandler((_, e) =>
        {
            if (!motion || HighContrast) return;
            Move(e);
            Fade(Dark ? Tokens.LightDark : Tokens.LightLight);
        }), true);
        element.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler((_, e) => { if (shown > 0) Move(e); }), true);
        element.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler((_, _) => { if (shown > 0) Fade(0); }), true);
        element.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler((_, _) => { if (shown > 0) Fade(0); }), true);
    }
}
