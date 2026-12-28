using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Nomi;

public sealed partial class MainWindow
{
    private ScrollViewer? nomiScroll;
    private StackPanel? nomiList;

    private UIElement NomiThread(ChatThread thread)
    {
        var list = new StackPanel { Spacing = 16, Padding = new Thickness(0, 0, 0, ThreadClearance), HorizontalAlignment = HorizontalAlignment.Center };
        nomiList = list;
        AutomationProperties.SetName(list, thread.Title);
        foreach (var entry in thread.Items) list.Children.Add(entry.Role == "user" ? UserBubble(entry) : NomiMessage(entry));
        list.Children.Add(NomiComposer());
        nomiScroll = new ScrollViewer { Content = list, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        nomiScroll.SizeChanged += (_, args) => list.Width = Math.Min(760, Math.Max(0, args.NewSize.Width));
        DispatcherQueue.TryEnqueue(() => nomiScroll?.ChangeView(null, nomiScroll.ScrollableHeight, null, true));
        return nomiScroll;
    }

    private UIElement UserBubble(ChatEntry entry)
    {
        var stack = new StackPanel { Spacing = 6 };
        foreach (var name in entry.Documents)
        {
            var file = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            file.Children.Add(new FontIcon { Glyph = "\uE8A5", FontSize = 13, Foreground = Palette("NomiInk2") });
            file.Children.Add(Text(name, tier.Label, "NomiInk2"));
            stack.Children.Add(new Border { Child = file, Background = Palette("NomiSurface"), CornerRadius = new CornerRadius(Tokens.RadiusControl), Padding = new Thickness(10, 7, 10, 7) });
        }
        var body = Text(entry.Text, tier.Body);
        body.LineHeight = tier.Body * 1.45;
        body.TextWrapping = TextWrapping.Wrap;
        body.IsTextSelectionEnabled = true;
        stack.Children.Add(body);
        var bubble = new Border
        {
            Child = stack, HorizontalAlignment = HorizontalAlignment.Right, MaxWidth = 608, Padding = new Thickness(16, 12, 16, 12),
            CornerRadius = new CornerRadius(16, 16, 4, 16), Background = Palette("NomiSurface2"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1)
        };
        return Labeled(bubble, $"{T("chatYou")} : {entry.Text}", "NomiUser");
    }

    private UIElement NomiMessage(ChatEntry entry)
    {
        var live = entry == liveEntry;
        var body = new StackPanel { Spacing = 0 };
        var who = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 0, 0, 12) };
        foreach (var width in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star) })
            who.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        var orb = NomiOrb(18, live);
        if (!HighContrast && Palette("NomiLumiere") is SolidColorBrush lumiere && Palette("NomiAccent") is SolidColorBrush braise)
        {
            var glow = new RadialGradientBrush { Center = new Windows.Foundation.Point(0.35, 0.3), GradientOrigin = new Windows.Foundation.Point(0.35, 0.3), RadiusX = 0.75, RadiusY = 0.75 };
            glow.GradientStops.Add(new GradientStop { Color = Microsoft.UI.Colors.White, Offset = 0 });
            glow.GradientStops.Add(new GradientStop { Color = lumiere.Color, Offset = 0.4 });
            glow.GradientStops.Add(new GradientStop { Color = braise.Color, Offset = 1 });
            orb.Fill = glow;
        }
        orb.Margin = new Thickness(0);
        orb.VerticalAlignment = VerticalAlignment.Center;
        who.Children.Add(orb);
        var name = Text("Nomi", tier.Label);
        name.FontWeight = FontWeights.SemiBold;
        name.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(name, 1);
        who.Children.Add(name);
        if (entry.Model.Length > 0)
        {
            var model = Text($"{entry.Model} · {T("nomiOnThisPc")}", 12, "NomiInk3");
            model.HorizontalAlignment = HorizontalAlignment.Right;
            model.VerticalAlignment = VerticalAlignment.Center;
            model.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(model, 2);
            who.Children.Add(model);
        }
        body.Children.Add(who);
        if (entry.Steps.Length > 0 && !entry.Failed)
        {
            var steps = StepsView(entry, live);
            ((FrameworkElement)steps).Margin = new Thickness(0, 0, 0, 12);
            body.Children.Add(steps);
        }
        var reply = new StackPanel { Spacing = 0 };
        body.Children.Add(reply);
        var proven = !live && entry.Calculation.Length > 0 && Proven(entry);
        var figure = proven ? ProofFigure(entry) : "";
        var placed = false;
        var posed = PosedView(entry);
        posed.Visibility = Visibility.Collapsed;
        posed.Margin = new Thickness(0, 12, 0, 0);
        foreach (var paragraph in entry.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var at = !placed && figure.Length > 0 ? FigureAt(paragraph, figure) : -1;
            if (at < 0)
            {
                reply.Children.Add(Paragraph(paragraph));
                continue;
            }
            if (paragraph[..at].Trim() is { Length: > 0 } before) reply.Children.Add(Paragraph(before));
            reply.Children.Add(ProofView(figure, posed));
            if (paragraph[(at + figure.Length)..].Trim() is { Length: > 0 } after) reply.Children.Add(Paragraph(after));
            placed = true;
        }
        if (!live && entry.Calculation.Length > 0 && !placed) reply.Children.Add(proven ? ProofView(figure, posed) : PosedView(entry));
        if (proven) reply.Children.Add(new Grid { MinHeight = 14, Children = { posed } });
        if (live && entry.Text.Length == 0) reply.Children.Add(new ProgressBar { IsIndeterminate = true, MaxWidth = 160, HorizontalAlignment = HorizontalAlignment.Left });
        if (entry.Stopped) reply.Children.Add(Text(T("nomiStopped"), tier.Label, "NomiInk3"));
        if (!live && !entry.Failed && entry.Actions.Count > 0) reply.Children.Add(ActionCards(entry));
        if (!live && entry.Failed)
        {
            var retry = Chip(T("nomiRetry"), "NomiChip", "\uE72C", "NomiRetry");
            retry.HorizontalAlignment = HorizontalAlignment.Left;
            retry.Margin = new Thickness(0, 8, 0, 0);
            retry.Click += async (_, _) => await Regenerate(entry);
            reply.Children.Add(retry);
        }
        var card = new Border
        {
            Child = body, Background = Palette("NomiGlass"), BorderBrush = Palette("NomiGlassEdge"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20), Padding = new Thickness(20, 18, 20, 18),
            Shadow = (Microsoft.UI.Xaml.Media.Shadow)Application.Current.Resources["NomiShadow"], Translation = new System.Numerics.Vector3(0, 0, 12)
        };
        var answer = Labeled(card, $"Nomi : {entry.Text}", "NomiAnswer");
        if (!live && !entry.Failed)
        {
            answer.IsTabStop = true;
            answer.UseSystemFocusVisuals = true;
            answer.ContextFlyout = AnswerMenu(entry, answer);
        }
        return answer;
    }

    private TextBlock Paragraph(string text)
    {
        var block = RichText(text, tier.Body);
        block.LineHeight = tier.Body * 1.55;
        return block;
    }

    private static ContentControl Labeled(UIElement content, string name, string id)
    {
        var control = new ContentControl { Content = content, IsTabStop = false, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(control, name);
        AutomationProperties.SetAutomationId(control, id);
        return control;
    }

    // The calculation as the engine ran it, so every figure in the answer can be checked.
    private FrameworkElement PosedView(ChatEntry entry)
    {
        var panel = new StackPanel { Spacing = 4, Padding = new Thickness(14, 10, 14, 10), CornerRadius = new CornerRadius(Tokens.RadiusControl), Background = Palette("NomiSurface2"), HorizontalAlignment = HorizontalAlignment.Left };
        panel.Children.Add(Text(T("nomiPosed"), tier.Label, "NomiInk3"));
        foreach (var line in entry.Calculation)
        {
            var row = Text(line, tier.Body, "NomiInk2");
            row.IsTextSelectionEnabled = true;
            row.TextWrapping = TextWrapping.Wrap;
            panel.Children.Add(row);
        }
        return Labeled(panel, $"{T("nomiPosed")} : {string.Join(" ; ", entry.Calculation)}", "NomiPosed");
    }

    private UIElement StepsView(ChatEntry entry, bool live)
    {
        var steps = new WrapPanel { Spacing = 8 };
        var names = new List<string>();
        for (var index = 0; index < entry.Steps.Length; index++)
        {
            var done = !live || index < liveStep;
            var current = live && index == liveStep;
            var label = T($"nomiStep_{entry.Steps[index]}");
            names.Add(label);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            row.Children.Add(current
                ? new ProgressRing { Width = 14, Height = 14, IsActive = true }
                : new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 14, Height = 14, Fill = done ? Palette("NomiSage") : null, Stroke = done ? null : Palette("NomiLineStrong"), StrokeThickness = 1.5, VerticalAlignment = VerticalAlignment.Center });
            var text = Text(label, 12, current ? "NomiInk" : "NomiInk2");
            text.LineHeight = 12 * 1.55;
            text.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            text.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(text);
            var pebble = new Border { Child = row, Background = Palette("NomiSurface"), BorderBrush = Palette(current ? "NomiLumiere" : "NomiLine"), BorderThickness = new Thickness(1), Padding = new Thickness(8, 5, 11, 5) };
            Capsule(pebble);
            steps.Children.Add(pebble);
            if (current) Reveal(pebble, 10);
        }
        var view = Labeled(steps, live ? T("nomiStepsLive") : string.Join(", ", names), "NomiSteps");
        if (!live) AutomationProperties.SetHelpText(view, string.Format(CultureInfo.CurrentCulture, T("nomiThought"), entry.Seconds.ToString("0.#", CultureInfo.CurrentCulture)));
        return view;
    }

    private static bool Proven(ChatEntry entry) => entry.Verified == true && !entry.Failed && !entry.Stopped && entry.Certificate is { } proof
        && System.Text.Json.JsonSerializer.Deserialize<CalcCertificate>(proof)?.Status == "verified";

    // La preuve: a figure checked twice carries a double line; the posed calculation opens under it.
    private static int FigureAt(string text, string figure)
    {
        for (var at = text.IndexOf(figure, StringComparison.Ordinal); at >= 0; at = text.IndexOf(figure, at + 1, StringComparison.Ordinal))
        {
            var end = at + figure.Length;
            var joinedBefore = at > 0 && (char.IsDigit(text[at - 1]) || at > 1 && text[at - 1] is ',' or '.' && char.IsDigit(text[at - 2]));
            var joinedAfter = end < text.Length && (char.IsDigit(text[end]) || end + 1 < text.Length && text[end] is ',' or '.' && char.IsDigit(text[end + 1]));
            if (!joinedBefore && !joinedAfter) return at;
        }
        return -1;
    }

    private static string ProofFigure(ChatEntry entry)
    {
        var last = entry.Calculation[^1];
        var cut = last.LastIndexOf('=');
        return cut >= 0 && entry.Calculation[0] != "schema = repartition" ? last[(cut + 1)..].Trim() : "";
    }

    private UIElement ProofView(string figure, FrameworkElement posed)
    {
        var stack = new StackPanel { Spacing = 8 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        if (figure.Length > 0)
        {
            var big = new StackPanel { Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
            var number = Text(figure, tier.Figure, "NomiInk");
            number.FontWeight = FontWeights.SemiBold;
            number.CharacterSpacing = -30;
            number.Margin = new Thickness(0, 4, 0, 0);
            number.LineHeight = tier.Figure * 1.2;
            number.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            number.FontFamily = (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["NomiMono"];
            number.IsTextSelectionEnabled = true;
            AutomationProperties.SetHelpText(number, T("proofNote"));
            big.Children.Add(number);
            var trait = new Border { Height = 8, BorderBrush = Palette("NomiSage"), BorderThickness = new Thickness(0, 1.5, 0, 1.5) };
            AutomationProperties.SetAccessibilityView(trait, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            big.Children.Add(trait);
            if (motion)
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(trait);
                visual.Scale = new System.Numerics.Vector3(0, 1, 1);
                var draw = ScalarSpring(0, 1, Tokens.SettleSpring);
                draw.DelayTime = TimeSpan.FromMilliseconds(100);
                visual.StartAnimation("Scale.X", draw);
            }
            head.Children.Add(big);
        }
        var open = Chip(T("proofNote"), "NomiGhost", ((char)0xE73E).ToString(), "NomiProof");
        open.Foreground = Palette("NomiSage");
        open.FontSize = 12;
        open.Padding = new Thickness(4, 4, 6, 4);
        open.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(open, T("proofNote"));
        open.Click += (_, _) =>
        {
            posed.Visibility = posed.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            if (posed.Visibility == Visibility.Visible) Reveal(posed, 8);
        };
        head.Children.Add(open);
        stack.Children.Add(head);
        return stack;
    }
}
