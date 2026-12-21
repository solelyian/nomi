using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;

namespace Nomi;

// During the call: the live preview, what Nomi is doing, and the call controls.
public sealed partial class MainWindow
{
    private Grid? callGrid;
    private ImageBrush? previewImage;
    private FrameworkElement? previewWaiting;
    private TextBlock? callClock;
    private TextBlock? callSeen;
    private TextBlock? callActivityText;
    private TextBlock? callMessage;
    private bool focusSized;

    private Border? callShared;
    private Ellipse? callArc;
    private Border? callCard;

    private double CallHeight() => PreHeight();

    // The call keeps the layout of the demo: the shared window lit on the left, the call card on the right.
    private Grid CallView()
    {
        var grid = FocusGrid();
        if (!focusSized)
        {
            focusSized = true;
            FocusPanel.SizeChanged += (_, _) => { if (callGrid is not null) callGrid.Height = CallHeight(); };
        }
        callGrid = grid;
        grid.SizeChanged += (_, _) => UpdateBeam();
        var head = FocusHead(true);
        Grid.SetColumnSpan(head, 2);
        grid.Children.Add(head);
        var shared = LiveShared();
        Grid.SetRow(shared, 1);
        grid.Children.Add(shared);
        var side = CallSide();
        Grid.SetRow(side, 1);
        Grid.SetColumn(side, 1);
        grid.Children.Add(side);
        var others = OtherWindows();
        Grid.SetRow(others, 2);
        Grid.SetColumnSpan(others, 2);
        grid.Children.Add(others);
        return grid;
    }

    private FrameworkElement LiveShared()
    {
        var watching = focusState == "watching" && !HighContrast;
        var paused = focusState == "paused";
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var bar = new Grid { ColumnSpacing = 8 };
        foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        for (var dot = 0; dot < 3; dot++) dots.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = Palette("NomiLineStrong") });
        bar.Children.Add(dots);
        var title = Text(focusWindow is { Handle: var handle, Title: var name } && handle != IntPtr.Zero ? name : call!.Window, 12, "NomiInk3");
        title.Margin = new Thickness(4, 0, 0, 0);
        title.MaxLines = 1;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(title, 1);
        bar.Children.Add(title);
        callActivityText = Text(ActivityLabel(), 12, "NomiInk2");
        AutomationProperties.SetAutomationId(callActivityText, "CallActivity");
        AutomationProperties.SetLiveSetting(callActivityText, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        Grid.SetColumn(callActivityText, 2);
        bar.Children.Add(callActivityText);
        callSeen = Text(SeenLabel(), 12, "NomiInk3");
        ToolTipService.SetToolTip(callSeen, T("callRate"));
        Grid.SetColumn(callSeen, 3);
        bar.Children.Add(callSeen);
        grid.Children.Add(new Border { Padding = new Thickness(12, 8, 12, 8), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(0, 0, 0, 1), Child = bar });

        var body = new Grid();
        previewImage = new ImageBrush { ImageSource = callPreview, Stretch = Stretch.Uniform, AlignmentY = AlignmentY.Top, Opacity = paused ? 0.3 : 1 };
        var picture = new Border { CornerRadius = new CornerRadius(0, 0, 15, 15), Background = previewImage };
        AutomationProperties.SetName(picture, string.Format(T("callPreviewName"), call!.Window));
        AutomationProperties.SetAutomationId(picture, "CallPreview");
        body.Children.Add(picture);
        previewWaiting = null;
        if (paused) body.Children.Add(Centered(T("focusPausedLong"), "\uE769"));
        else if (callPreview is null)
        {
            previewWaiting = Centered(T("callFirstImage"), "\uE7B3");
            body.Children.Add(previewWaiting);
        }
        var tags = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(12, 11, 12, 0), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
        var live = new Border { Padding = new Thickness(9, 3, 9, 3), Background = Palette(paused ? "NomiSurface2" : "NomiAccent") };
        Capsule(live);
        var liveText = Text(T(paused ? "focusPaused" : "sharedLive"), 11.5, paused ? "NomiInk2" : "NomiAccentInk");
        liveText.FontWeight = FontWeights.SemiBold;
        live.Child = liveText;
        tags.Children.Add(live);
        if (call.Points.LastOrDefault(point => !point.Fixed && point.Window == call.Window) is { } open)
        {
            var look = Text(string.Format(T("callLookHere"), open.Issue.Row), 11.5, "NomiInk");
            var lookTag = new Border { Padding = new Thickness(9, 3, 9, 3), Background = Palette("NomiLumiereSoft"), Child = look };
            Capsule(lookTag);
            tags.Children.Add(lookTag);
        }
        body.Children.Add(tags);
        Grid.SetRow(body, 1);
        grid.Children.Add(body);
        var card = new Border
        {
            Background = Palette("NomiSurface"), CornerRadius = new CornerRadius(16), Child = grid,
            BorderBrush = watching ? Tinted("NomiLumiere", 0.7) : Palette("NomiLine"), BorderThickness = new Thickness(1)
        };
        callShared = card;
        card.SizeChanged += (_, _) => UpdateBeam();
        if (!watching) return card;
        var halo = new Grid();
        halo.Children.Add(new Border { Margin = new Thickness(-6), CornerRadius = new CornerRadius(22), BorderThickness = new Thickness(6), BorderBrush = Tinted("NomiLumiere", 0.12), IsHitTestVisible = false });
        halo.Children.Add(card);
        return halo;
    }

    private SolidColorBrush Tinted(string key, double alpha)
    {
        var color = ((SolidColorBrush)Palette(key)).Color;
        return new SolidColorBrush(Windows.UI.Color.FromArgb((byte)Math.Round(alpha * 255), color.R, color.G, color.B));
    }

    private StackPanel Centered(string text, string glyph)
    {
        var stack = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(new FontIcon { Glyph = glyph, FontSize = 22, Foreground = Palette("NomiInk3") });
        var label = Text(text, tier.Label, "NomiInk3");
        label.TextAlignment = TextAlignment.Center;
        stack.Children.Add(label);
        return stack;
    }

    private Border CallSide()
    {
        var grid = new Grid { RowSpacing = 14 };
        foreach (var height in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
            grid.RowDefinitions.Add(new RowDefinition { Height = height });
        var title = Text(T("callWith"), tier.Body);
        title.FontWeight = FontWeights.SemiBold;
        AutomationProperties.SetHeadingLevel(title, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
        grid.Children.Add(title);
        var ring = FocusRing(true);
        Grid.SetRow(ring, 1);
        grid.Children.Add(ring);
        callMessage = CardLine(focusMessage, tier.Label, "NomiAccent");
        callMessage.Visibility = focusMessage.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetAutomationId(callMessage, "FocusMessage");
        AutomationProperties.SetLiveSetting(callMessage, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        Grid.SetRow(callMessage, 2);
        grid.Children.Add(callMessage);
        feedPanel = new StackPanel { Spacing = 8 };
        feedScroll = new ScrollViewer { Content = feedPanel, MinHeight = 60, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollMode = ScrollMode.Disabled };
        AutomationProperties.SetName(feedScroll, T("callCaptions"));
        AutomationProperties.SetAutomationId(feedScroll, "CallCaptions");
        foreach (var line in call!.Lines) feedPanel.Children.Add(LineView(line));
        feedScroll.Loaded += (_, _) => ScrollEnd();
        Grid.SetRow(feedScroll, 3);
        grid.Children.Add(feedScroll);
        var composer = CallComposer();
        Grid.SetRow(composer, 4);
        grid.Children.Add(composer);
        var controls = CallControls();
        Grid.SetRow(controls, 5);
        grid.Children.Add(controls);
        callCard = CallGlass(grid);
        callCard.SizeChanged += (_, _) => UpdateBeam();
        return callCard;
    }

    private Border CallGlass(UIElement child)
    {
        var card = new Border
        {
            Background = Palette("NomiGlassStrong"), BorderBrush = Palette("NomiGlassEdge"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20), Padding = new Thickness(18), Child = child,
            Shadow = (Shadow)Application.Current.Resources["NomiShadow"], Translation = new System.Numerics.Vector3(0, 0, 14)
        };
        Mark(card, "FocusCall", T("callWith"));
        return card;
    }

    private string SeenLabel() =>
        string.Format(T("callLastSeen"), call?.LastSeen is { } seen ? seen.ToString("HH:mm:ss", CultureInfo.CurrentCulture) : "—");
}
