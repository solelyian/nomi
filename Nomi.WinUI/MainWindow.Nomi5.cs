using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Nomi;

public sealed partial class MainWindow
{
    private ScrollViewer? nomiScroll;

    private UIElement NomiThread(ChatThread thread)
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var list = new StackPanel { Spacing = 22, MaxWidth = 720, Padding = new Thickness(24, 10, 24, 24), HorizontalAlignment = HorizontalAlignment.Center };
        AutomationProperties.SetName(list, thread.Title);
        foreach (var entry in thread.Items) list.Children.Add(entry.Role == "user" ? UserBubble(entry) : NomiMessage(entry));
        nomiScroll = new ScrollViewer { Content = list, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        grid.Children.Add(nomiScroll);
        nomiScroll.SizeChanged += (_, args) => list.Width = Math.Min(720, Math.Max(0, args.NewSize.Width));
        DispatcherQueue.TryEnqueue(() => nomiScroll?.ChangeView(null, nomiScroll.ScrollableHeight, null, true));
        var bottom = new StackPanel { Padding = new Thickness(20, 0, 20, 4) };
        bottom.Children.Add(NomiComposer());
        var hint = Text(T("nomiHint"), tier.Small, "NomiInk3");
        hint.TextAlignment = TextAlignment.Center;
        hint.Margin = new Thickness(0, 7, 0, 0);
        bottom.Children.Add(hint);
        Grid.SetRow(bottom, 1);
        grid.Children.Add(bottom);
        return grid;
    }

    private UIElement UserBubble(ChatEntry entry)
    {
        var stack = new StackPanel { Spacing = 6 };
        foreach (var name in entry.Documents)
        {
            var file = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            file.Children.Add(new FontIcon { Glyph = "\uE8A5", FontSize = 13, Foreground = Palette("NomiInk2") });
            file.Children.Add(Text(name, tier.Label, "NomiInk2"));
            stack.Children.Add(new Border { Child = file, Background = Palette("NomiSurface2"), CornerRadius = new CornerRadius(Tokens.RadiusControl), Padding = new Thickness(10, 7, 10, 7) });
        }
        var body = Text(entry.Text, tier.Body + 2);
        body.TextWrapping = TextWrapping.Wrap;
        body.IsTextSelectionEnabled = true;
        stack.Children.Add(body);
        var bubble = new Border
        {
            Child = stack, HorizontalAlignment = HorizontalAlignment.Right, MaxWidth = 560, Padding = new Thickness(15, 11, 15, 11),
            CornerRadius = new CornerRadius(Tokens.RadiusPanel, Tokens.RadiusPanel, Tokens.RadiusTag, Tokens.RadiusPanel), Background = Palette("NomiSurface"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1)
        };
        return Labeled(bubble, $"{T("chatYou")} : {entry.Text}", "NomiUser");
    }

    private UIElement NomiMessage(ChatEntry entry)
    {
        var live = entry == liveEntry;
        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(NomiOrb(28, live));
        var body = new StackPanel { Spacing = 8 };
        Grid.SetColumn(body, 1);
        grid.Children.Add(body);
        if (entry.Steps.Length > 0 && !entry.Failed) body.Children.Add(StepsView(entry, live));
        foreach (var paragraph in entry.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var text = RichText(paragraph, tier.Body);
            text.IsTextSelectionEnabled = true;
            text.LineHeight = 24;
            text.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(text);
        }
        if (!live && entry.Calculation.Length > 0) body.Children.Add(Proven(entry) ? ProofView(entry) : PosedView(entry));
        if (live && entry.Text.Length == 0) body.Children.Add(new ProgressBar { IsIndeterminate = true, MaxWidth = 160, HorizontalAlignment = HorizontalAlignment.Left });
        if (entry.Stopped) body.Children.Add(Text(T("nomiStopped"), tier.Label, "NomiInk3"));
        if (!live && !entry.Failed && entry.Actions.Count > 0) body.Children.Add(ActionCards(entry));
        if (!live) body.Children.Add(MessageTools(entry));
        return Labeled(grid, $"Nomi : {entry.Text}", "NomiAnswer");
    }

    private static ContentControl Labeled(UIElement content, string name, string id)
    {
        var control = new ContentControl { Content = content, IsTabStop = false, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(control, name);
        AutomationProperties.SetAutomationId(control, id);
        return control;
    }

    // The calculation as the engine ran it, so every figure in the answer can be checked.
    private UIElement PosedView(ChatEntry entry)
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
        for (var index = 0; index < entry.Steps.Length; index++)
        {
            var done = !live || index < liveStep;
            var current = live && index == liveStep;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(current ? new ProgressRing { Width = 12, Height = 12, IsActive = true } : new FontIcon { Glyph = done ? "\uE73E" : "\uE91F", FontSize = done ? 11 : 6, Foreground = Palette(done ? "NomiSage" : "NomiInk3") });
            row.Children.Add(Text(T($"nomiStep_{entry.Steps[index]}"), tier.Label, current ? "NomiInk" : "NomiInk2"));
            var pebble = new Border { Child = row, Background = Palette("NomiSurface"), BorderBrush = Palette(current ? "NomiLumiere" : "NomiLine"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(99), Padding = new Thickness(8, 5, 11, 5) };
            steps.Children.Add(pebble);
            if (current) Reveal(pebble, 10);
        }
        if (live)
        {
            return Labeled(steps, T("nomiStepsLive"), "NomiSteps");
        }
        var expander = new Expander
        {
            Header = Text(string.Format(CultureInfo.CurrentCulture, T("nomiThought"), entry.Seconds.ToString("0.#", CultureInfo.CurrentCulture)), tier.Label, "NomiInk3"),
            Content = steps, Padding = new Thickness(4, 4, 4, 4), MinHeight = 0, HorizontalAlignment = HorizontalAlignment.Left, Background = null, BorderThickness = new Thickness(0)
        };
        AutomationProperties.SetAutomationId(expander, "NomiSteps");
        return expander;
    }

    private static bool Proven(ChatEntry entry) => entry.Verified == true && !entry.Failed && !entry.Stopped && entry.Certificate is { } proof
        && System.Text.Json.JsonSerializer.Deserialize<CalcCertificate>(proof)?.Status == "verified";

    // La preuve: a figure checked twice carries a double line; the posed calculation opens under it.
    private UIElement ProofView(ChatEntry entry)
    {
        var stack = new StackPanel { Spacing = 8 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        var last = entry.Calculation[^1];
        var cut = last.LastIndexOf('=');
        var figure = cut >= 0 && entry.Calculation[0] != "schema = repartition" ? last[(cut + 1)..].Trim() : "";
        if (figure.Length > 0)
        {
            var big = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            var number = Text(figure, tier.Figure, "NomiInk");
            number.FontWeight = FontWeights.SemiBold;
            number.FontFamily = (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["NomiMono"];
            number.IsTextSelectionEnabled = true;
            AutomationProperties.SetHelpText(number, T("proofNote"));
            big.Children.Add(number);
            var trait = new Border { Height = 5, BorderBrush = Palette("NomiSage"), BorderThickness = new Thickness(0, 1.5, 0, 1.5) };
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
        var posed = PosedView(entry);
        posed.Visibility = Visibility.Collapsed;
        var open = Chip(T("proofNote"), "NomiGhost", ((char)0xE73E).ToString(), "NomiProof");
        open.Foreground = Palette("NomiSage");
        open.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(open, T("proofNote"));
        open.Click += (_, _) =>
        {
            posed.Visibility = posed.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            if (posed.Visibility == Visibility.Visible) Reveal(posed, 8);
        };
        head.Children.Add(open);
        stack.Children.Add(head);
        stack.Children.Add(posed);
        return stack;
    }
}
