using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Nomi;

public sealed partial class MainWindow
{
    private Action? filRelay;

    private UIElement? TodayFigures(DateTimeOffset now, IReadOnlyList<WorkTask> plan, double planned, double ratio, int samples, bool over)
    {
        var doneToday = board.Tasks.Count(task => task.Completed is { } done && done.Date == now.Date);
        var total = doneToday + plan.Count;
        var due = board.Tasks.Where(task => task.Column != Columns.Done && task.Due is { } at && at.Date == now.Date).OrderBy(task => task.Due).FirstOrDefault();
        var figures = NumberMode == NumberModes.Figures || figuresPeek;
        var row = new WrapPanel { Spacing = 28, Margin = new Thickness(2, 4, 2, 2) };
        void Add(string id, string value, string label, bool mono, bool warn, string spoken)
        {
            var stack = new StackPanel { Spacing = 2 };
            var number = Text(value, tier.Heading * 1.2, warn ? "NomiSand" : "NomiInk");
            number.FontWeight = FontWeights.Bold;
            number.MaxLines = 2;
            number.TextWrapping = TextWrapping.WrapWholeWords;
            number.MaxWidth = 240;
            number.TextTrimming = TextTrimming.CharacterEllipsis;
            if (mono) number.FontFamily = (FontFamily)Application.Current.Resources["NomiMono"];
            stack.Children.Add(number);
            var caption = Text(label, tier.Label, warn ? "NomiSand" : "NomiInk3");
            caption.MaxWidth = 240;
            caption.TextTrimming = TextTrimming.CharacterEllipsis;
            stack.Children.Add(caption);
            var box = new Border { Child = stack };
            Mark(box, id, spoken);
            row.Children.Add(box);
        }
        if (total > 0)
        {
            var value = string.Format(CultureInfo.CurrentCulture, T("todayDoneOf"), doneToday, total);
            Add("MetricDone", value, T("metricDone"), figures, false, $"{T("metricDone")} : {value}");
        }
        if (plan.Count > 0)
        {
            var label = over ? T("metricOver") : T("metricPlanned");
            Add("MetricPlanned", Minutes(planned), label, figures, over, $"{label} : {Minutes(planned)}");
        }
        if (due is { Due: { } dueAt })
            Add("MetricDue", At(dueAt), $"{T("todayDue")} · {due.Title}", figures, false, $"{T("todayDue")} : {due.Title}, {At(dueAt)}");
        if (samples >= 3)
        {
            var pace = Readable.Pace(ratio, language);
            Add("MetricPace", pace, T("metricPace"), false, false, $"{T("metricPace")} : {pace}");
        }
        return row.Children.Count == 0 ? null : row;
    }

    private UIElement Spotlight(Border hero)
    {
        if (HighContrast) return hero;
        hero.BorderBrush = Palette("NomiLumiere");
        var ring = new Border
        {
            CornerRadius = new CornerRadius(Tokens.RadiusPanel + 4), Margin = new Thickness(-4), Opacity = 0.7,
            Background = Palette("NomiLumiereSoft"), IsHitTestVisible = false
        };
        AutomationProperties.SetAccessibilityView(ring, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        var host = new Grid();
        host.Children.Add(ring);
        host.Children.Add(hero);
        return host;
    }

    private Border PlanTimeline(IReadOnlyList<WorkTask> plan, DateTimeOffset now, double ratio)
    {
        var day = profile.Day;
        var start = new DateTimeOffset(now.Date, now.Offset) + day.Start;
        var end = new DateTimeOffset(now.Date, now.Offset) + day.End;
        var events = new List<(DateTimeOffset From, DateTimeOffset To, string Title, string Kind)>();
        var lunchFrom = new DateTimeOffset(now.Date, now.Offset) + day.LunchStart;
        var lunchTo = new DateTimeOffset(now.Date, now.Offset) + day.LunchEnd;
        events.Add((lunchFrom, lunchTo, T("todayLunch"), "pause"));
        var meetings = Meetings(now).Where(item => item.End > start && item.Start < end).ToArray();
        foreach (var meeting in meetings) events.Add((meeting.Start, meeting.End, meeting.Title, "meet"));
        foreach (var task in board.Tasks.Where(task => task.Completed is { } done && done.Date == now.Date && task.Spent(now) > 0))
        {
            var finished = task.Completed!.Value;
            events.Add((finished.AddSeconds(-task.Spent(now)), finished, task.Title, "done"));
        }
        var cursor = now > start ? now : start;
        var hero = board.Active ?? plan.FirstOrDefault();
        DateTimeOffset? current = null;
        foreach (var task in plan)
        {
            var minutes = Math.Max(10, TaskBoard.Remaining(task, now) * ratio);
            var moved = true;
            while (moved)
            {
                moved = false;
                foreach (var busy in events.Where(item => item.Kind is "pause" or "meet"))
                    if (cursor < busy.To && cursor.AddMinutes(minutes) > busy.From) { cursor = busy.To; moved = true; }
            }
            if (cursor >= end) break;
            if (task == hero) current = cursor;
            events.Add((cursor, cursor.AddMinutes(minutes) < end ? cursor.AddMinutes(minutes) : end, task.Title, "task"));
            cursor = cursor.AddMinutes(minutes);
        }

        var stack = new StackPanel { Spacing = 8 };
        var head = new Grid { ColumnSpacing = 8 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = Text(T("dayThread"), tier.Body);
        title.FontWeight = FontWeights.SemiBold;
        AutomationProperties.SetHeadingLevel(title, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
        head.Children.Add(title);
        var legend = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (kind, label) in new[] { ("task", T("legendTask")), ("meet", T("legendMeeting")), ("pause", T("legendPause")) })
        {
            legend.Children.Add(new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(Tokens.RadiusFine), Background = kind == "task" ? Palette("NomiAccent") : EventBrush(kind), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            legend.Children.Add(Text(label, tier.Small, "NomiInk3"));
        }
        Grid.SetColumn(legend, 1);
        head.Children.Add(legend);
        stack.Children.Add(head);

        var track = new Grid { Height = 98, Margin = new Thickness(0, 4, 0, 0) };
        var figures = NumberMode == NumberModes.Figures || figuresPeek;
        void Lay(double width)
        {
            track.Children.Clear();
            if (width <= 0) return;
            var clock = Now;
            var span = (end - start).TotalMinutes;
            double X(DateTimeOffset at) => Math.Clamp((at - start).TotalMinutes / span, 0, 1) * width;
            track.Children.Add(new Border { Height = 2, CornerRadius = new CornerRadius(1), Background = Palette("NomiLine"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 48, 0, 0) });
            if (clock > start)
                track.Children.Add(new Border
                {
                    Width = X(clock), Height = 66, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 16, 0, 0),
                    Background = Palette("NomiHover"), CornerRadius = new CornerRadius(Tokens.RadiusField, 0, 0, Tokens.RadiusField)
                });
            foreach (var item in events.Where(item => item.To > start && item.From < end).OrderBy(item => item.Kind == "pause" ? 0 : 1))
            {
                var left = X(item.From);
                var size = Math.Max(6, X(item.To) - left - 3);
                var lit = item.Kind == "task" && item.From == current;
                var label = Text(item.Title, tier.Small, item.Kind == "meet" ? "NomiMeetInk" : item.Kind == "done" ? "NomiInk3" : "NomiInk");
                label.FontWeight = FontWeights.SemiBold;
                label.TextTrimming = TextTrimming.CharacterEllipsis;
                label.TextWrapping = TextWrapping.NoWrap;
                if (item.Kind == "done") label.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
                var content = new StackPanel { Spacing = 1 };
                content.Children.Add(label);
                if (size >= 64)
                {
                    var time = Text(At(item.From), tier.Small, "NomiInk3");
                    time.TextTrimming = TextTrimming.CharacterEllipsis;
                    time.TextWrapping = TextWrapping.NoWrap;
                    if (figures) time.FontFamily = (FontFamily)Application.Current.Resources["NomiMono"];
                    content.Children.Add(time);
                }
                var block = new Border
                {
                    Width = size, Height = 56, CornerRadius = new CornerRadius(Tokens.RadiusField), Padding = new Thickness(8, 7, 7, 0),
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(left, 21, 0, 0),
                    Background = lit ? Palette("NomiSurface") : EventBrush(item.Kind),
                    BorderBrush = lit ? Palette("NomiLumiere") : Palette(item.Kind is "task" or "done" ? "NomiAccent" : "NomiInk"),
                    BorderThickness = lit ? new Thickness(1.5) : item.Kind is "task" or "done" ? new Thickness(3, 0, 0, 0) : new Thickness(HighContrast ? 1 : 0),
                    Opacity = item.Kind == "done" ? 0.55 : 1, Child = size >= 40 ? content : null
                };
                var spoken = $"{item.Title} · {Readable.Span(item.From, item.To, clock, NumberMode, language, day)}";
                ToolTipService.SetToolTip(block, spoken);
                AutomationProperties.SetName(block, spoken);
                track.Children.Add(block);
            }
            if (clock > start && clock < end)
            {
                var x = X(clock);
                if (!HighContrast)
                    track.Children.Add(new Border { Width = 10, Height = 66, CornerRadius = new CornerRadius(5), Background = Palette("NomiLumiereSoft"), IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(x - 5, 16, 0, 0) });
                var marker = new Border { Width = 2, Height = 70, Background = Palette("NomiAccent"), CornerRadius = new CornerRadius(1), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(x - 1, 12, 0, 0) };
                AutomationProperties.SetName(marker, $"{T("todayNow")} · {At(clock)}");
                track.Children.Add(marker);
                var pillText = Text(figures ? At(clock) : T("todayNow"), tier.Small, "NomiAccentInk");
                pillText.FontWeight = FontWeights.SemiBold;
                if (figures) pillText.FontFamily = (FontFamily)Application.Current.Resources["NomiMono"];
                var pill = new Border { Background = Palette("NomiAccent"), CornerRadius = new CornerRadius(Tokens.RadiusTag), Padding = new Thickness(7, 0, 7, 1), Child = pillText, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
                AutomationProperties.SetAccessibilityView(pill, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
                pill.SizeChanged += (_, args) => pill.Margin = new Thickness(Math.Clamp(x - args.NewSize.Width / 2, 0, Math.Max(0, width - args.NewSize.Width)), 0, 0, 0);
                track.Children.Add(pill);
            }
            (DateTimeOffset At, string Text)[] marks = figures
                ? Enumerable.Range(0, (int)(end - start).TotalHours + 1).Select(hour => (start.AddHours(hour), At(start.AddHours(hour)))).ToArray()
                : [(start, T("axisMorning")), (lunchFrom, T("axisNoon")), (lunchTo, T("axisAfternoon")), (end, T("axisEnd"))];
            for (var index = 0; index < marks.Length; index++)
            {
                var tick = Text(marks[index].Text, tier.Small, "NomiInk3");
                if (figures) tick.FontFamily = (FontFamily)Application.Current.Resources["NomiMono"];
                var last = index == marks.Length - 1;
                tick.HorizontalAlignment = last ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                tick.VerticalAlignment = VerticalAlignment.Top;
                tick.Margin = last ? new Thickness(0, 82, 0, 0) : new Thickness(Math.Max(0, X(marks[index].At) - (index == 0 ? 0 : 12)), 82, 0, 0);
                track.Children.Add(tick);
            }
            if (plan.Count == 0 && meetings.Length == 0)
            {
                var hint = Text(T("todayPlanEmpty"), tier.Label, "NomiInk3");
                hint.HorizontalAlignment = HorizontalAlignment.Right;
                hint.TextWrapping = TextWrapping.WrapWholeWords;
                hint.MaxWidth = width * 0.45;
                hint.Margin = new Thickness(0, 24, 0, 0);
                track.Children.Add(hint);
            }
        }
        track.SizeChanged += (_, args) => { if (Math.Abs(args.NewSize.Width - args.PreviousSize.Width) > 0.5) Lay(args.NewSize.Width); };
        filRelay = () => { if (!FocusInside(track)) Lay(track.ActualWidth); };
        stack.Children.Add(track);
        var card = Glass(stack, 18);
        Mark(card, "DayPlan", T("dayThread"));
        return card;
    }

    private UIElement DraftPeek(string draft)
    {
        var stack = new StackPanel { Spacing = 4 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        head.Children.Add(new FontIcon { Glyph = "", FontSize = 12, Foreground = Palette("NomiAccent") });
        var title = Text(T("todayDraftBy"), tier.Small, "NomiAccent");
        title.FontWeight = FontWeights.SemiBold;
        head.Children.Add(title);
        stack.Children.Add(head);
        var body = Text($"« {Short(draft.Replace('\n', ' '), 160)} »", tier.Label, "NomiInk2");
        body.TextWrapping = TextWrapping.WrapWholeWords;
        body.MaxLines = 3;
        body.TextTrimming = TextTrimming.CharacterEllipsis;
        stack.Children.Add(body);
        var box = new Border { Child = stack, Padding = new Thickness(12, 10, 12, 10), CornerRadius = new CornerRadius(Tokens.RadiusCard), Background = Palette("NomiSurface"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1) };
        AutomationProperties.SetName(box, $"{T("todayDraftBy")} : {draft}");
        AutomationProperties.SetAutomationId(box, "TodayDraft");
        return box;
    }

    private Brush EventBrush(string kind) => Palette(kind switch
    {
        "meet" => "NomiMeet",
        "pause" => "NomiSageSoft",
        _ => "NomiSurface2"
    });
}
