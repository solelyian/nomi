using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Nomi;

// Before the call: what to share, how to talk to Nomi, and when it may speak on its own.
public sealed partial class MainWindow
{
    private const int FocusMinutes = 25;
    private Grid? preGrid;
    private bool preSized;
    private Flyout? focusFlyout;

    private string VisionName => vision.Model.Split(" · ")[0];

    private double PreHeight() => Math.Max(420, FocusPanel.ActualHeight);

    // Before the call, as in the demo: the shared window on the left, the call on the right, the other windows below.
    private UIElement PreCallView()
    {
        if (!focusListed) LoadWindows();
        if (focusWindow is null && focusChoices.Count > 0) focusWindow = focusChoices[0];
        var grid = FocusGrid();
        if (!preSized)
        {
            preSized = true;
            FocusPanel.SizeChanged += (_, _) => { if (preGrid is not null) preGrid.Height = PreHeight(); };
        }
        preGrid = grid;
        var head = FocusHead();
        Grid.SetColumnSpan(head, 2);
        grid.Children.Add(head);
        var shared = SharedView();
        Grid.SetRow(shared, 1);
        grid.Children.Add(shared);
        var side = CallCard();
        Grid.SetRow(side, 1);
        Grid.SetColumn(side, 1);
        grid.Children.Add(side);
        var others = OtherWindows();
        Grid.SetRow(others, 2);
        Grid.SetColumnSpan(others, 2);
        grid.Children.Add(others);
        return grid;
    }

    private Grid FocusGrid()
    {
        var grid = new Grid { ColumnSpacing = tier.Gap, RowSpacing = tier.Gap, Height = PreHeight() };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(tier.Name == Tokens.Compact.Name ? 300 : 340) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        return grid;
    }

    private Grid FocusHead(bool live = false)
    {
        var head = new Grid { ColumnSpacing = 16 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titles = new StackPanel();
        titles.Children.Add(Heading(T("focus")));
        var sub = Text(T("focusSub"), tier.Body, "NomiInk2");
        sub.Margin = new Thickness(0, 4, 0, 0);
        sub.TextWrapping = TextWrapping.WrapWholeWords;
        ToolTipService.SetToolTip(sub, T("callPrivacy"));
        AutomationProperties.SetHelpText(sub, T("callPrivacy"));
        AutomationProperties.SetAutomationId(sub, "FocusPrivacy");
        titles.Children.Add(sub);
        head.Children.Add(titles);
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Bottom };
        if (live)
        {
            foreach (var tool in CallTools()) tools.Children.Add(tool);
        }
        else
        {
            tools.Children.Add(HeadTool(T("focusChange"), "FocusChoose", WindowTiles(), 660));
            tools.Children.Add(HeadTool(T("callOptions"), "CallOptionsOpen", OptionsView(), 600));
        }
        Grid.SetColumn(tools, 1);
        head.Children.Add(tools);
        return head;
    }

    private Button HeadTool(string label, string automation, UIElement content, double width)
    {
        var button = Chip(label, "NomiGhost", null, automation);
        button.FontSize = 12;
        button.FontWeight = FontWeights.SemiBold;
        button.Padding = new Thickness(10, 6, 10, 6);
        var presenter = new Style(typeof(FlyoutPresenter));
        presenter.Setters.Add(new Setter(FrameworkElement.MaxWidthProperty, width + 40));
        var flyout = new Flyout { Content = new ScrollViewer { Content = content, Width = width, MaxHeight = 560 }, FlyoutPresenterStyle = presenter };
        flyout.Opened += (_, _) => focusFlyout = flyout;
        button.Flyout = flyout;
        return button;
    }

    private StackPanel OptionsView()
    {
        var stack = new StackPanel { Spacing = 14 };
        stack.Children.Add(CallOptions());
        var tasks = board.Tasks.Where(task => task.Column is Columns.Todo or Columns.Doing).OrderBy(task => task.Column == Columns.Doing ? 0 : 1).ThenBy(task => task.Order).ToArray();
        var link = new ComboBox { MinWidth = 260, PlaceholderText = T("focusLinkNone"), VerticalAlignment = VerticalAlignment.Center };
        link.Items.Add(T("focusLinkNone"));
        foreach (var task in tasks) link.Items.Add(task.Title);
        var linked = Array.FindIndex(tasks, task => task.Id == (focusTaskId ?? board.Active?.Id));
        link.SelectedIndex = linked + 1;
        focusTaskId = linked >= 0 ? tasks[linked].Id : null;
        AutomationProperties.SetName(link, T("focusLink"));
        AutomationProperties.SetAutomationId(link, "FocusLink");
        link.SelectionChanged += (_, _) => focusTaskId = link.SelectedIndex <= 0 ? null : tasks[link.SelectedIndex - 1].Id;
        var linkRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var linkLabel = Text(T("focusLink"), tier.Label, "NomiInk2");
        linkLabel.VerticalAlignment = VerticalAlignment.Center;
        linkRow.Children.Add(linkLabel);
        linkRow.Children.Add(link);
        stack.Children.Add(linkRow);
        var privacy = Text(T("callPrivacy"), tier.Small, "NomiInk3");
        privacy.TextWrapping = TextWrapping.WrapWholeWords;
        stack.Children.Add(privacy);
        return stack;
    }

    private Border SharedView()
    {
        var choice = focusWindow;
        var name = choice is null ? T("focusChoose") : choice.Handle == IntPtr.Zero ? T("callWholeScreen") : choice.Title;
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        for (var dot = 0; dot < 3; dot++) bar.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = Palette("NomiLineStrong"), VerticalAlignment = VerticalAlignment.Center });
        var title = Text(name, 12, "NomiInk3");
        title.Margin = new Thickness(4, 0, 0, 0);
        title.MaxLines = 1;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        bar.Children.Add(title);
        grid.Children.Add(new Border { Padding = new Thickness(12, 8, 12, 8), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(0, 0, 0, 1), Child = bar });
        FrameworkElement body = choice is not null && choice.Handle != IntPtr.Zero && thumbnails.TryGetValue(choice.Handle, out var bitmap)
            ? new Border { CornerRadius = new CornerRadius(0, 0, 15, 15), Background = new ImageBrush { ImageSource = bitmap, Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top } }
            : SharedSkeleton();
        AutomationProperties.SetAccessibilityView(body, AccessibilityView.Raw);
        Grid.SetRow(body, 1);
        grid.Children.Add(body);
        var card = new Border { Background = Palette("NomiSurface"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Child = grid };
        Mark(card, "FocusShared", string.Format(T("callPreviewName"), name));
        return card;
    }

    private StackPanel SharedSkeleton()
    {
        var doc = new StackPanel { Spacing = 10, Padding = new Thickness(28, 22, 28, 22) };
        doc.Children.Add(SkeletonLine(0.45, 18, 0.16, 6, 0, 8));
        foreach (var (share, top) in new[] { (0.92, 0.0), (0.88, 0), (0.95, 0), (0.70, 0), (0.84, 0), (0.90, 14), (0.76, 0), (0.93, 0), (0.60, 0) })
            doc.Children.Add(SkeletonLine(share, 10, 0.08, 5, top, 0));
        return doc;
    }

    private Grid SkeletonLine(double share, double height, double alpha, double radius, double top, double bottom)
    {
        var ink = ((SolidColorBrush)Palette("NomiInk")).Color;
        var row = new Grid { Height = height, Margin = new Thickness(0, top, 0, bottom) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - share, GridUnitType.Star) });
        row.Children.Add(new Border { CornerRadius = new CornerRadius(radius), Background = new SolidColorBrush(Windows.UI.Color.FromArgb((byte)Math.Round(alpha * 255), ink.R, ink.G, ink.B)) });
        return row;
    }

    private Border CallCard()
    {
        var preparing = visionPreparation is not null;
        var grid = new Grid { RowSpacing = 14 };
        foreach (var height in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
            grid.RowDefinitions.Add(new RowDefinition { Height = height });
        var title = Text(T("callWith"), tier.Body);
        title.FontWeight = FontWeights.SemiBold;
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
        grid.Children.Add(title);
        var ring = FocusRing();
        Grid.SetRow(ring, 1);
        grid.Children.Add(ring);

        var lines = new StackPanel { Spacing = 8 };
        lines.Children.Add(CardLine(T("callListensIntro"), tier.Label, "NomiInk2"));
        if (focusWindow is null) lines.Children.Add(CardLine(T(focusChoices.Count == 0 ? "focusNoWindows" : "focusChooseHelp"), tier.Label, "NomiInk3"));
        if (speechPreparation is not null)
        {
            var status = speechProgress.Stage == "model-downloading" ? Readable.Fraction(speechProgress.Fraction, language) : Label(speechProgress.Stage);
            var speaking = CardLine($"{speech.Model} · {status}", tier.Label, "NomiInk3");
            AutomationProperties.SetLiveSetting(speaking, AutomationLiveSetting.Polite);
            lines.Children.Add(speaking);
        }
        if (focusMessage.Length > 0)
        {
            var message = CardLine(focusMessage, tier.Label, "NomiAccent");
            AutomationProperties.SetAutomationId(message, "FocusMessage");
            AutomationProperties.SetLiveSetting(message, AutomationLiveSetting.Polite);
            lines.Children.Add(message);
        }
        var transcript = new ScrollViewer { Content = lines, MinHeight = 60, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Grid.SetRow(transcript, 2);
        grid.Children.Add(transcript);
        if (!vision.HasModel || preparing)
        {
            var need = NeedView(preparing);
            Grid.SetRow(need, 3);
            grid.Children.Add(need);
        }
        var action = CallAction(preparing);
        action.HorizontalAlignment = HorizontalAlignment.Stretch;
        Grid.SetRow(action, 4);
        grid.Children.Add(action);
        return CallGlass(grid);
    }

    private FrameworkElement CallAction(bool preparing)
    {
        if (preparing)
        {
            var fraction = visionProgress.Stage == "model-downloading" ? visionProgress.Fraction : 0;
            var label = Text(string.Format(T("visionGetting"), Readable.Fraction(fraction, language)), tier.Body, "NomiAccentInk");
            label.FontWeight = FontWeights.SemiBold;
            label.HorizontalAlignment = HorizontalAlignment.Center;
            AutomationProperties.SetLiveSetting(label, AutomationLiveSetting.Polite);
            var hi = ((SolidColorBrush)Palette("NomiAccentHi")).Color;
            var accent = ((SolidColorBrush)Palette("NomiAccent")).Color;
            var fill = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(1, 0) };
            foreach (var (color, offset) in new[] { (hi, 0.0), (hi, fraction), (accent, fraction), (accent, 1.0) })
                fill.GradientStops.Add(new GradientStop { Color = color, Offset = offset });
            return new Border { Background = fill, CornerRadius = new CornerRadius(Tokens.RadiusControl), Padding = new Thickness(16, 9, 16, 9), Child = label };
        }
        Button button;
        if (!vision.HasModel)
        {
            button = Primary(string.Format(T("visionGet"), VisionName), "VisionDownload");
            var note = $"{VisionName} · {string.Format(T("visionMissing"), Gigabytes(vision.Bytes))}. {T("visionNote")}";
            ToolTipService.SetToolTip(button, note);
            AutomationProperties.SetHelpText(button, note);
            button.Click += async (_, _) => await PrepareVision(true);
        }
        else
        {
            button = Primary(T("callStart"), "FocusStart");
            button.IsEnabled = focusWindow is not null;
            button.Click += async (_, _) => await StartFocus();
        }
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        return button;
    }

    private TextBlock CardLine(string value, double size, string ink)
    {
        var line = Text(value, size, ink);
        line.TextWrapping = TextWrapping.WrapWholeWords;
        line.LineHeight = Line(size, 1.45);
        return line;
    }

    private const double RingDash = Math.PI * 20;

    private Grid FocusRing(bool live = false)
    {
        var ring = new Grid { Width = 132, Height = 132, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
        ring.Children.Add(new Ellipse { Stroke = Palette("NomiLine"), StrokeThickness = 6, Margin = new Thickness(3) });
        var arc = new Ellipse
        {
            Stroke = Palette("NomiAccent"), StrokeThickness = 6, Margin = new Thickness(3), StrokeDashCap = PenLineCap.Round,
            StrokeDashArray = new DoubleCollection { RingDash, RingDash },
            RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5), RenderTransform = new RotateTransform { Angle = -90 }
        };
        ring.Children.Add(arc);
        var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var time = Text($"{FocusMinutes:00}:00", 24);
        time.FontFamily = Mono;
        time.FontWeight = FontWeights.SemiBold;
        time.HorizontalAlignment = HorizontalAlignment.Center;
        center.Children.Add(time);
        var of = Text(T("focusOf"), 11, "NomiInk3");
        of.HorizontalAlignment = HorizontalAlignment.Center;
        center.Children.Add(of);
        ring.Children.Add(center);
        AutomationProperties.SetAccessibilityView(ring, AccessibilityView.Raw);
        if (live)
        {
            callArc = arc;
            callClock = time;
            UpdateRing();
        }
        return ring;
    }

    // The ring counts down the focus time of the call; past it, the clock shows the overtime.
    private void UpdateRing()
    {
        if (callClock is null || callArc is null) return;
        var left = FocusMinutes * 60 - (Now - focusStarted).TotalSeconds;
        callClock.Text = left >= 0 ? Clock(left) : $"+{Clock(-left)}";
        callArc.StrokeDashOffset = RingDash * (1 - Math.Clamp(left / (FocusMinutes * 60), 0, 1));
    }

    private Border NeedView(bool preparing)
    {
        var stack = new StackPanel { Spacing = 4 };
        var said = CardLine(string.Format(T("visionNeed"), VisionName), 12, "NomiInk2");
        stack.Children.Add(said);
        var state = said;
        if (preparing)
        {
            var status = visionProgress.Stage == "model-downloading" ? $"{T("engineDownloading")} · {Readable.Fraction(visionProgress.Fraction, language)}" : T("engineBusy");
            state = CardLine(status, 12, "NomiInk3");
            stack.Children.Add(state);
        }
        else if (visionProgress.Stage is not ("vision-idle" or "local-model-ready" or "model-downloading"))
        {
            state = CardLine(Label(visionProgress.Stage), 12, "NomiAccent");
            stack.Children.Add(state);
        }
        AutomationProperties.SetAutomationId(state, "VisionStatus");
        AutomationProperties.SetLiveSetting(state, AutomationLiveSetting.Polite);
        if (preparing)
        {
            var stop = Chip(T("stop"), "NomiGhost", null, "VisionCancel");
            stop.FontSize = 12;
            stop.Padding = new Thickness(8, 4, 8, 4);
            stop.Click += (_, _) => visionPreparation?.Cancel();
            stack.Children.Add(stop);
        }
        var need = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 10, 12, 10), Background = Palette("NomiSandSoft"), Child = stack };
        Mark(need, "VisionCard", T("visionTitle"));
        return need;
    }

    private Region OtherWindows()
    {
        var row = new Grid { ColumnSpacing = 10 };
        var others = focusChoices.Select((choice, index) => (choice, id: $"FocusWindow_{index}")).Append((choice: WholeScreen, id: "FocusWindow_screen"))
            .Where(item => focusWindow is not { } shared || shared.Handle != item.choice.Handle).Take(3).ToArray();
        for (var index = 0; index < 3; index++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            if (index >= others.Length) continue;
            var (choice, id) = others[index];
            var screen = choice.Handle == IntPtr.Zero;
            var content = new StackPanel { Spacing = 2 };
            var name = Text(screen ? T("callWholeScreen") : choice.Process, 12, "NomiInk2");
            name.FontWeight = FontWeights.SemiBold;
            name.MaxLines = 1;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            content.Children.Add(name);
            var sub = Text(screen ? T("callWholeScreenNote") : choice.Title, 12, "NomiInk3");
            sub.MaxLines = 1;
            sub.TextTrimming = TextTrimming.CharacterEllipsis;
            content.Children.Add(sub);
            var card = new Button
            {
                Content = content, Height = 58, Padding = new Thickness(12, 9, 12, 9),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Top,
                CornerRadius = new CornerRadius(12), Background = Palette("NomiSurface"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1)
            };
            AutomationProperties.SetName(card, $"{name.Text}, {sub.Text}");
            AutomationProperties.SetAutomationId(card, id);
            card.Click += (_, _) =>
            {
                if (call is not null)
                {
                    ChangeWindow(choice);
                    return;
                }
                focusWindow = choice;
                focusMessage = "";
                BuildFocus();
            };
            Grid.SetColumn(card, index);
            row.Children.Add(card);
        }
        var region = new Region();
        region.Children.Add(row);
        AutomationProperties.SetName(region, T("callOthers"));
        AutomationProperties.SetAutomationId(region, "FocusOthers");
        return region;
    }

    private Border CallOptions()
    {
        var grid = new Grid { ColumnSpacing = 28, RowSpacing = 18 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var mic = Option(T("callMicOption"), T("callMicNote"), callMic && speech.HasModel, speech.HasModel, "CallMicOption", on => callMic = on);
        if (!speech.HasModel)
        {
            if (speechPreparation is not null)
            {
                var status = speechProgress.Stage == "model-downloading"
                    ? $"{speech.Model} · {Readable.Fraction(speechProgress.Fraction, language)}" : $"{speech.Model} · {Label(speechProgress.Stage)}";
                var line = Text(status, tier.Label, "NomiInk2");
                AutomationProperties.SetLiveSetting(line, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
                mic.Children.Add(line);
                var stop = Chip(T("stop"), "NomiGhost", null, "CallSpeechStop");
                stop.HorizontalAlignment = HorizontalAlignment.Left;
                stop.Click += (_, _) => speechPreparation?.Cancel();
                mic.Children.Add(stop);
            }
            else
            {
                if (speechProgress.Stage is not ("vision-idle" or "local-model-ready" or "model-paused"))
                    mic.Children.Add(Text(Label(speechProgress.Stage), tier.Label, "NomiAccent"));
                var get = Chip(string.Format(T("callSpeechDownload"), Gigabytes(speech.Bytes)), "NomiChip", "\uE896", "CallSpeechDownload");
                get.HorizontalAlignment = HorizontalAlignment.Left;
                get.Click += (_, _) => _ = PrepareSpeech(true, load: false);
                mic.Children.Add(get);
            }
        }
        grid.Children.Add(mic);
        var hasVoice = Voice.HasVoice(language);
        var speaking = Option(T("callVoiceOption"), T(hasVoice ? "callVoiceNote" : "callNoVoice"), callVoice && hasVoice, hasVoice, "CallVoiceOption", on => callVoice = on);
        Grid.SetColumn(speaking, 1);
        grid.Children.Add(speaking);
        var mode = new StackPanel { Spacing = 6 };
        var title = Text(T("callModeTitle"), tier.Body);
        title.FontWeight = FontWeights.SemiBold;
        mode.Children.Add(title);
        mode.Children.Add(Text(T("callModeNote"), tier.Label, "NomiInk3"));
        mode.Children.Add(ModeSelector("Focus", false));
        Grid.SetRow(mode, 1);
        Grid.SetColumnSpan(mode, 2);
        grid.Children.Add(mode);
        var card = Glass(grid, 18);
        Mark(card, "CallOptions", T("callOptions"));
        return card;
    }

    private StackPanel Option(string title, string note, bool on, bool enabled, string automation, Action<bool> set)
    {
        var stack = new StackPanel { Spacing = 6 };
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var texts = new StackPanel { Spacing = 2 };
        var name = Text(title, tier.Body);
        name.FontWeight = FontWeights.SemiBold;
        texts.Children.Add(name);
        texts.Children.Add(Text(note, tier.Label, "NomiInk3"));
        row.Children.Add(texts);
        var toggle = new ToggleSwitch { IsOn = on, IsEnabled = enabled, OnContent = "", OffContent = "", MinWidth = 0, VerticalAlignment = VerticalAlignment.Top };
        AutomationProperties.SetName(toggle, title);
        AutomationProperties.SetAutomationId(toggle, automation);
        toggle.Toggled += (_, _) => set(toggle.IsOn);
        Grid.SetColumn(toggle, 1);
        row.Children.Add(toggle);
        stack.Children.Add(row);
        return stack;
    }

    private Border ModeSelector(string prefix, bool brief)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var (mode, key) in new[] { (CallModes.Ask, "callModeAsk"), (CallModes.Problem, "callModeProblem"), (CallModes.Comment, "callModeComment") })
        {
            var label = T(brief ? $"{key}Short" : key);
            var toggle = new ToggleButton { Content = label, Style = (Style)Application.Current.Resources["NomiSegment"], IsChecked = callMode == mode };
            AutomationProperties.SetName(toggle, T(key));
            AutomationProperties.SetAutomationId(toggle, $"{prefix}Mode_{mode}");
            toggle.Click += (_, _) =>
            {
                callMode = mode;
                if (call is not null) call.Mode = mode;
                if (focusScreen != "pre")
                {
                    BuildFocus();
                    return;
                }
                foreach (var other in row.Children.OfType<ToggleButton>()) other.IsChecked = other == toggle;
            };
            row.Children.Add(toggle);
        }
        var border = new Border { Background = Palette("NomiSurface2"), CornerRadius = new CornerRadius(Tokens.RadiusField), Padding = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Left, Child = row };
        AutomationProperties.SetName(border, T("callModeTitle"));
        return border;
    }
}
