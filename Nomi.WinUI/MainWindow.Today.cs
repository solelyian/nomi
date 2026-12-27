using System.Globalization;
using System.Text.Json;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Nomi;

public sealed partial class MainWindow
{
    private Action? filRelay;

    private sealed record DaySeg(DateTimeOffset From, DateTimeOffset To, string Title, string Kind, WorkTask? Task);

    private Windows.UI.Color ColorOf(string key) => Palette(key) is SolidColorBrush solid ? solid.Color : Colors.Transparent;

    private Brush Tint(string key, double alpha)
    {
        var color = ColorOf(key);
        return new SolidColorBrush(Windows.UI.Color.FromArgb((byte)Math.Round(alpha * color.A), color.R, color.G, color.B));
    }

    private FontFamily Mono => (FontFamily)Application.Current.Resources["NomiMono"];

    private Ellipse OrbDot(double size)
    {
        var brush = new RadialGradientBrush { Center = new Windows.Foundation.Point(0.35, 0.3), GradientOrigin = new Windows.Foundation.Point(0.35, 0.3), RadiusX = 0.75, RadiusY = 0.75 };
        brush.GradientStops.Add(new GradientStop { Color = Colors.White, Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = ColorOf("NomiLumiere"), Offset = 0.4 });
        brush.GradientStops.Add(new GradientStop { Color = ColorOf("NomiAccent"), Offset = 1 });
        var orb = new Ellipse { Width = size, Height = size, Fill = HighContrast ? Palette("NomiAccent") : brush };
        AutomationProperties.SetAccessibilityView(orb, AccessibilityView.Raw);
        return orb;
    }

    private List<DaySeg> DaySegments(DateTimeOffset now, IReadOnlyList<WorkTask> plan, double ratio, DateTimeOffset? until = null)
    {
        var day = profile.Day;
        var date = new DateTimeOffset(now.Date, now.Offset);
        var list = new List<DaySeg> { new(date + day.LunchStart, date + day.LunchEnd, T("todayLunch"), "pause", null) };
        foreach (var meeting in Meetings(now)) list.Add(new(meeting.Start, meeting.End, meeting.Title, "meet", null));
        foreach (var task in board.Tasks.Where(task => task.Completed is { } done && done.Date == now.Date && task.SpentSeconds > 0))
            list.Add(new(task.Completed!.Value.AddSeconds(-task.SpentSeconds), task.Completed.Value, task.Title, "done", task));
        var busy = list.Where(item => item.Kind is "pause" or "meet").ToArray();
        DateTimeOffset Clear(DateTimeOffset at, double minutes)
        {
            var moved = true;
            while (moved)
            {
                moved = false;
                foreach (var item in busy)
                    if (at < item.To && at.AddMinutes(minutes) > item.From) { at = item.To; moved = true; }
            }
            return at;
        }
        DateTimeOffset RunStart(DateTimeOffset at)
        {
            while (list.FirstOrDefault(item => item.Kind != "pause" && item.From < at && Math.Abs((item.To - at).TotalMinutes) < 1) is { } before) at = before.From;
            return at;
        }
        var cursor = now > date + day.Start ? now : date + day.Start;
        var limit = until ?? date.AddDays(1);
        foreach (var task in plan)
        {
            var minutes = Math.Max(10, TaskBoard.Remaining(task, now) * ratio);
            DateTimeOffset from;
            if (task.RunningSince is not null)
            {
                from = now.AddSeconds(-task.Spent(now));
                if (from < date) from = date;
                var exact = TaskBoard.RemainingExact(task, now);
                minutes = exact > 0 ? exact * ratio : 10;
                var resume = Clear(now, minutes);
                if (resume > now)
                {
                    list.Add(new(from, now, task.Title, "task", task));
                    from = resume;
                }
                cursor = resume;
            }
            else
            {
                cursor = Clear(cursor, minutes);
                if (cursor - RunStart(cursor) >= TimeSpan.FromHours(3))
                {
                    var pause = new DaySeg(cursor, cursor.AddMinutes(15), T("legendPause"), "pause", null);
                    list.Add(pause);
                    busy = [.. busy, pause];
                    cursor = Clear(pause.To, minutes);
                }
                from = cursor;
            }
            if (from >= limit) break;
            var to = cursor.AddMinutes(minutes);
            list.Add(new(from, to < limit ? to : limit, task.Title, "task", task));
            cursor = to;
        }
        return list.OrderBy(item => item.From).ToList();
    }

    private void BuildToday()
    {
        TodayBody.Children.Clear();
        liveTimers.Clear();
        filRelay = null;
        var now = Now;
        var day = profile.Day;
        var date = new DateTimeOffset(now.Date, now.Offset);
        var plan = board.Plan(now);
        var (ratio, _) = board.Pace();
        var segs = DaySegments(now, plan, ratio);
        var hero = board.Active ?? plan.FirstOrDefault();
        var heroSeg = segs.LastOrDefault(item => item.Kind == "task" && item.Task == hero);
        var doneToday = board.Tasks.Where(task => task.Completed is { } done && done.Date == now.Date).ToArray();
        var planned = plan.Sum(task => TaskBoard.Remaining(task, now)) * ratio;
        var dayEnd = date + day.End;
        var last = DaySegments(now, plan, ratio, DateTimeOffset.MaxValue).Where(item => item.Kind == "task").Select(item => item.To).DefaultIfEmpty(dayEnd).Max();
        var over = plan.Count == 0 ? 0 : (last - dayEnd).TotalMinutes;

        var settle = tier.Title * 1.15 + tier.Body * 1.45 - Line(tier.Title, 1.15) - Line(tier.Body, 1.45);
        var head = new Grid { ColumnSpacing = 16, Margin = new Thickness(0, 0, 0, tier.Gap * 1.4 + settle) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titles = new StackPanel();
        var greet = T(now.Hour < 12 ? "greetMorning" : now.Hour < 18 ? "greetAfternoon" : "greetEvening");
        if (profile.Name is { Length: > 0 } name) greet = string.Format(CultureInfo.CurrentCulture, T("greetNamed"), greet, name);
        var h1 = Text(greet, tier.Title);
        h1.FontWeight = FontWeights.Bold;
        h1.CharacterSpacing = -10;
        h1.LineHeight = Line(tier.Title, 1.15);
        h1.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        AutomationProperties.SetHeadingLevel(h1, AutomationHeadingLevel.Level1);
        titles.Children.Add(h1);
        var sub = Text("", tier.Body, "NomiInk2");
        sub.Margin = new Thickness(0, 6, 0, 0);
        sub.TextWrapping = TextWrapping.WrapWholeWords;
        sub.MaxWidth = tier.Body * 38;
        sub.LineHeight = Line(tier.Body, 1.45);
        sub.HorizontalAlignment = HorizontalAlignment.Left;
        if (plan.Count == 0) sub.Text = T(doneToday.Length > 0 ? "todayAllDone" : "todayFreeDay");
        else
        {
            sub.Inlines.Add(new Run { Text = string.Format(CultureInfo.CurrentCulture, T("todayLeft"), Minutes(planned)) + " " });
            sub.Inlines.Add(over > 0
                ? new Run { Text = string.Format(CultureInfo.CurrentCulture, T("todayOver"), Minutes(over)), Foreground = Palette("NomiSand"), FontWeight = FontWeights.SemiBold }
                : new Run { Text = string.Format(CultureInfo.CurrentCulture, T("todayFits"), At(dayEnd)) });
        }
        AutomationProperties.SetAutomationId(sub, "TodaySummary");
        titles.Children.Add(sub);
        head.Children.Add(titles);
        var dayName = Languages.Get(language).Day(now);
        if (dayName.Length > 0) dayName = char.ToUpper(dayName[0], CultureInfo.CurrentCulture) + dayName[1..];
        var dateText = Text(dayName, tier.Label, "NomiInk3");
        dateText.VerticalAlignment = VerticalAlignment.Bottom;
        dateText.Margin = new Thickness(0, 0, 0, 2);
        Grid.SetColumn(dateText, 1);
        head.Children.Add(dateText);
        TodayBody.Children.Add(head);

        if (rescue is not null)
        {
            var card = RescueCard(now, ratio);
            card.Margin = new Thickness(0, 0, 0, tier.Gap);
            card.KeyDown += (_, args) =>
            {
                if (args.Key != Windows.System.VirtualKey.Escape) return;
                args.Handled = true;
                rescue = null;
                Refresh();
            };
            TodayBody.Children.Add(card);
        }

        var grid = new Grid { ColumnSpacing = tier.Gap, RowSpacing = tier.Gap };
        var stacked = tier.Name == "Compact";
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.55, GridUnitType.Star) });
        if (!stacked) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(HeroCard(now, hero, heroSeg, doneToday.Length > 0));
        if (!stacked)
        {
            var next = NextCard(segs, heroSeg, now);
            Grid.SetColumn(next, 1);
            grid.Children.Add(next);
        }
        TodayBody.Children.Add(grid);
        Reveal(grid, 12, 60);

        var figures = TodayFigures(now, plan, doneToday, last, over);
        if (figures is not null) TodayBody.Children.Add(figures);
        var fil = FilHost(segs, heroSeg, now, plan, over);
        if (figures is null) fil.Margin = new Thickness(0, tier.Gap, 0, 0);
        TodayBody.Children.Add(fil);
        Reveal(fil, 12, 160);
    }

    private UIElement HeroCard(DateTimeOffset now, WorkTask? task, DaySeg? seg, bool anyDone)
    {
        var stack = new StackPanel();
        string eyebrow, title;
        string? lead = null;
        var dot = "NomiAccent";
        if (task is not null)
        {
            eyebrow = seg is { } at && at.From > now.AddMinutes(1) ? string.Format(CultureInfo.CurrentCulture, T("heroAt"), At(at.From)) : T("todayNow");
            title = task.Title;
        }
        else if (anyDone) { eyebrow = T("heroDoneEyebrow"); title = T("heroDoneTitle"); lead = T("heroDoneLead"); dot = "NomiSage"; }
        else { eyebrow = T("heroFreeEyebrow"); title = T("heroFreeTitle"); lead = T("heroFreeLead"); }

        stack.Children.Add(Brow(eyebrow, dot));
        var name = Text(title, tier.Heading * 1.35);
        name.FontWeight = FontWeights.SemiBold;
        name.CharacterSpacing = -10;
        name.TextWrapping = TextWrapping.WrapWholeWords;
        name.Margin = new Thickness(0, 10, 0, 8);
        name.LineHeight = Line(tier.Heading * 1.35, 1.2);
        name.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        AutomationProperties.SetHeadingLevel(name, AutomationHeadingLevel.Level2);
        stack.Children.Add(name);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (task is not null)
        {
            var meta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
            void Meta(params (string Text, bool Bold)[] parts)
            {
                var block = Text("", tier.Label, "NomiInk2");
                foreach (var (text, bold) in parts)
                    block.Inlines.Add(bold ? new Run { Text = text, FontWeight = FontWeights.SemiBold, Foreground = Palette("NomiInk") } : new Run { Text = text });
                meta.Children.Add(block);
            }
            if (task.Estimate > 0) Meta((Minutes(task.Estimate), true), (" " + T("heroPlanned"), false));
            if (seg is not null) Meta((T("heroUntil") + " ", false), (At(seg.To), true));
            if (task.Space is { Length: > 0 } space) Meta((Current.Contexts.FirstOrDefault(item => item.Id == space)?.Title ?? space, false));
            stack.Children.Add(meta);
            stack.Children.Add(DraftLine(task));
            var focus = Primary(T("startFocus"), "TodayStartFocus");
            var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            label.Children.Add(new FontIcon { Glyph = "\uF5B0", FontSize = 12 });
            label.Children.Add(new TextBlock { Text = T("startFocus") });
            focus.Content = label;
            focus.Click += (_, _) =>
            {
                if (task.RunningSince is null) board.Start(task, Now);
                focusTaskId = task.Id;
                Show("focus");
            };
            actions.Children.Add(focus);
            var done = Chip(T("markDone"), "NomiChip", null, "ActiveDone");
            done.Click += (_, _) => { Move(task, Columns.Done); Refresh(); };
            actions.Children.Add(done);
            var later = Chip(T("heroLater"), "NomiGhost", null, "ActiveLater");
            later.Click += (_, _) => Later(task);
            actions.Children.Add(later);
            HeroButtons(actions);
        }
        else
        {
            var body = Text(lead!, tier.Body, "NomiInk2");
            body.TextWrapping = TextWrapping.WrapWholeWords;
            body.Margin = new Thickness(0, 0, 0, 20);
            stack.Children.Add(body);
            if (!anyDone)
            {
                var add = Primary(T("todayAddTask"), "TodayAddTask");
                add.Click += (_, _) => RequestBox.Focus(FocusState.Programmatic);
                actions.Children.Add(add);
            }
            var open = Chip(T("openBoard"), "NomiChip", null, "TodayOpenBoard");
            open.Click += (_, _) => Show("board");
            actions.Children.Add(open);
        }
        stack.Children.Add(actions);

        return LitCard(stack, "ActiveTask", T("activeTask"));
    }

    private StackPanel Brow(string text, string dot)
    {
        var brow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(-4, 0, 0, 0) };
        var mark = new Grid { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center };
        if (!HighContrast) mark.Children.Add(new Ellipse { Width = 16, Height = 16, Fill = Tint(dot, 0.16) });
        mark.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = Palette(dot) });
        brow.Children.Add(mark);
        var browText = Text(text, tier.Label, dot);
        browText.FontWeight = FontWeights.SemiBold;
        browText.VerticalAlignment = VerticalAlignment.Center;
        brow.Children.Add(browText);
        return brow;
    }

    private void HeroButtons(Panel actions)
    {
        foreach (var button in actions.Children.OfType<Button>())
        {
            button.FontSize = tier.Body;
            button.Padding = new Thickness(16, 9, 16, 9);
            if (button.Content is string caption) button.Content = new TextBlock { Text = caption };
            foreach (var line in button.Content is Panel panel ? panel.Children.OfType<TextBlock>() : button.Content is TextBlock only ? [only] : [])
            {
                line.LineHeight = Line(tier.Body, NormalLine);
                line.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            }
        }
    }

    private UIElement LitCard(UIElement stack, string id, string name, Thickness? padding = null)
    {
        var inner = new Grid();
        if (!HighContrast)
        {
            var glow = new RadialGradientBrush { Center = new Windows.Foundation.Point(0.5, 0.5), GradientOrigin = new Windows.Foundation.Point(0.5, 0.5), RadiusX = 0.5, RadiusY = 0.5 };
            glow.GradientStops.Add(new GradientStop { Color = ((SolidColorBrush)Tint("NomiLumiere", 0.35)).Color, Offset = 0 });
            glow.GradientStops.Add(new GradientStop { Color = ((SolidColorBrush)Tint("NomiLumiere", 0)).Color, Offset = 1 });
            var sun = new Border { Background = glow, IsHitTestVisible = false, Opacity = Dark ? Tokens.DaylightDark : 1 };
            AutomationProperties.SetAccessibilityView(sun, AccessibilityView.Raw);
            var sky = new Canvas { IsHitTestVisible = false };
            sky.Children.Add(sun);
            inner.Children.Add(sky);
            inner.SizeChanged += (_, args) =>
            {
                var (w, h) = (args.NewSize.Width + 64, args.NewSize.Height + 58);
                sun.Width = w * 0.7;
                sun.Height = h * 1.4;
                Canvas.SetLeft(sun, w * 0.4 - 32);
                Canvas.SetTop(sun, -h * 0.4 - 30);
            };
        }
        inner.Children.Add(stack);
        inner.SizeChanged += (_, args) => inner.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(-32, -30, args.NewSize.Width + 64, args.NewSize.Height + 58) };
        var card = new Border
        {
            CornerRadius = new CornerRadius(20), Padding = padding ?? new Thickness(32, 30, 32, 28), Background = Palette("NomiSurface"),
            BorderBrush = HighContrast ? Palette("NomiLine") : Tint("NomiLumiere", 0.5), BorderThickness = new Thickness(1), Child = inner
        };
        Mark(card, id, name);
        if (HighContrast) return card;
        var lift = new Grid { IsHitTestVisible = false, Margin = new Thickness(6) };
        var compositor = ElementCompositionPreview.GetElementVisual(lift).Compositor;
        var caster = compositor.CreateSpriteVisual();
        caster.Brush = compositor.CreateColorBrush(ColorOf("NomiAccent"));
        var drop = compositor.CreateDropShadow();
        drop.Color = ColorOf("NomiAccent");
        drop.Opacity = 0.35f;
        drop.BlurRadius = 50;
        caster.Shadow = drop;
        ElementCompositionPreview.SetElementChildVisual(lift, caster);
        lift.SizeChanged += (_, args) =>
        {
            caster.Size = new System.Numerics.Vector2((float)Math.Max(0, args.NewSize.Width - 40), (float)Math.Max(0, args.NewSize.Height - 40));
            caster.Offset = new System.Numerics.Vector3(20, 40, 0);
        };
        var host = new Grid { Margin = new Thickness(-6) };
        host.Children.Add(lift);
        host.Children.Add(new Border { CornerRadius = new CornerRadius(26), Padding = new Thickness(6), Background = Tint("NomiLumiere", 0.1), Child = card });
        return host;
    }

    private UIElement DraftLine(WorkTask task)
    {
        var text = Text("", tier.Label, "NomiInk2");
        text.TextWrapping = TextWrapping.WrapWholeWords;
        text.LineHeight = Line(tier.Label, 1.45);
        if (draftTaskId == task.Id && drafting is not null) text.Inlines.Add(new Run { Text = T("draftWriting") });
        else
        {
            var ready = draftTaskId == task.Id && draftText.Length > 0;
            text.Inlines.Add(new Run { Text = (ready ? Short(draftText.Replace('\n', ' '), 140) : T("draftOffer")) + " " });
            var link = new Hyperlink { UnderlineStyle = UnderlineStyle.Single, Foreground = Palette("NomiInk") };
            link.Inlines.Add(new Run { Text = T(ready ? "draftView" : "draftPrepare") });
            var taskId = task.Id;
            link.Click += async (_, _) =>
            {
                if (ready) { OpenSheet(taskId); return; }
                await WriteFirstStep(taskId);
                Refresh();
            };
            AutomationProperties.SetAutomationId(link, ready ? "TodayDraftView" : "TodayDraftWrite");
            AutomationProperties.SetName(link, T(ready ? "draftView" : "draftPrepare"));
            text.Inlines.Add(link);
        }
        var row = new Grid { ColumnSpacing = 10 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var orb = OrbDot(16);
        orb.VerticalAlignment = VerticalAlignment.Top;
        orb.Margin = new Thickness(0, 1, 0, 0);
        row.Children.Add(orb);
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        var box = new Border { Child = row, Padding = new Thickness(12, 10, 12, 10), CornerRadius = new CornerRadius(12), Background = Palette("NomiSurface2"), Margin = new Thickness(0, 16, 0, 20) };
        AutomationProperties.SetAutomationId(box, "TodayDraft");
        return box;
    }

    private Border NextCard(List<DaySeg> segs, DaySeg? heroSeg, DateTimeOffset now)
    {
        var stack = new StackPanel();
        var title = Text(T("todayNext"), tier.Label, "NomiInk3");
        title.FontWeight = FontWeights.SemiBold;
        title.Margin = new Thickness(0, 0, 0, 6);
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
        stack.Children.Add(title);
        var heroFrom = segs.FirstOrDefault(item => item.Kind == "task" && heroSeg is not null && item.Task == heroSeg.Task)?.From;
        var items = segs.Where(item => item.Kind is "task" or "meet" && (heroSeg is null || item.Task != heroSeg.Task) && item.To > now && (heroFrom is null || item.From >= heroFrom)).Take(4).ToArray();
        if (items.Length == 0) stack.Children.Add(Text(T("todayNextEmpty"), tier.Label, "NomiInk3"));
        for (var index = 0; index < items.Length; index++)
        {
            var item = items[index];
            var row = new Grid { ColumnSpacing = 12, Padding = new Thickness(0, 9, 0, 9), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(0, index == 0 ? 0 : 1, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 54 });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var time = Text(At(item.From), tier.Label, "NomiInk3");
            time.FontFamily = Mono;
            time.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(time);
            var name = Text(item.Title, tier.Body, item.Kind == "meet" ? "NomiMeetInk" : "NomiInk2");
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.TextWrapping = TextWrapping.NoWrap;
            Grid.SetColumn(name, 1);
            row.Children.Add(name);
            stack.Children.Add(row);
        }
        var card = new Border { Child = stack, CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 18, 18, 10), Background = Palette("NomiSurface"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1) };
        Mark(card, "TodayNext", T("todayNext"));
        return card;
    }

    private UIElement? TodayFigures(DateTimeOffset now, IReadOnlyList<WorkTask> plan, WorkTask[] doneToday, DateTimeOffset last, double over)
    {
        var row = new WrapPanel { Spacing = 28, Margin = new Thickness(2, tier.Gap * 1.2, 2, tier.Gap) };
        void Add(string id, string value, string label, bool warn)
        {
            var stack = new StackPanel { Spacing = 0 };
            var number = Text(value, tier.Heading * 1.2, warn ? "NomiSand" : "NomiInk");
            number.FontWeight = FontWeights.Bold;
            number.CharacterSpacing = -10;
            stack.Children.Add(number);
            var caption = Text(label, tier.Label, "NomiInk3");
            caption.MaxWidth = 220;
            caption.TextTrimming = TextTrimming.CharacterEllipsis;
            stack.Children.Add(caption);
            var box = new Border { Child = stack };
            Mark(box, id, $"{label} : {value}");
            row.Children.Add(box);
        }
        var total = doneToday.Length + plan.Count;
        if (total > 0)
            Add("MetricDone", NumberMode == NumberModes.Figures ? $"{doneToday.Length} / {total}" : string.Format(CultureInfo.CurrentCulture, T("todayDoneOf"), doneToday.Length, total), T("figTasksDone"), false);
        var focused = doneToday.Sum(task => task.SpentSeconds) / 60;
        if (focused >= 1) Add("MetricFocus", Minutes(focused), T("figFocus"), false);
        if (Meetings(now).Where(item => item.Start > now).OrderBy(item => item.Start).FirstOrDefault() is { } meeting)
            Add("MetricMeeting", At(meeting.Start), meeting.Title, false);
        if (plan.Count > 0) Add("MetricPlanned", At(last), T("figEnd"), over > 0);
        return row.Children.Count == 0 ? null : row;
    }

    private void ProposeRescue()
    {
        view = "today";
        rescue = DayRescue.Propose(board.Plan(Now), Now, profile.Day, board.Pace().Ratio);
        Refresh();
    }

    private void Later(WorkTask task)
    {
        var next = board.Plan(Now).FirstOrDefault(item => item != task);
        var before = JsonSerializer.Serialize(task);
        if (task.RunningSince is not null) board.Pause(task, Now);
        Move(task, Columns.Todo, next is null ? null : next.Order + 0.5);
        ShowToast(string.Format(CultureInfo.CurrentCulture, T("heroLaterToast"), task.Title), T("todayUndo"), () =>
        {
            var index = board.Tasks.FindIndex(item => item.Id == task.Id);
            if (JsonSerializer.Deserialize<WorkTask>(before) is { } saved && index >= 0)
            {
                if (saved.RunningSince is not null)
                    foreach (var other in board.Tasks.Where(item => item.RunningSince is not null && item.Id != task.Id).ToList()) board.Pause(other, Now);
                board.Tasks[index] = saved;
            }
            board.Save();
            Refresh();
        });
        Refresh();
    }

    private string HourMark(DateTimeOffset at)
    {
        if (language == "fr") return $"{at.Hour} h";
        var culture = CultureInfo.GetCultureInfo(Current.Locale);
        return at.ToString(culture.DateTimeFormat.ShortTimePattern.Contains('t') ? "h tt" : "H:mm", culture);
    }

    private Brush Hatch()
    {
        var soft = ColorOf("NomiSandSoft");
        var clear = Windows.UI.Color.FromArgb(0, soft.R, soft.G, soft.B);
        var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new(0, 0), EndPoint = new(8.5, 8.5), SpreadMethod = GradientSpreadMethod.Repeat };
        brush.GradientStops.Add(new GradientStop { Color = soft, Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = soft, Offset = 0.5 });
        brush.GradientStops.Add(new GradientStop { Color = clear, Offset = 0.5 });
        brush.GradientStops.Add(new GradientStop { Color = clear, Offset = 1 });
        return brush;
    }

    private StackPanel Legend()
    {
        var legend = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        AutomationProperties.SetAccessibilityView(legend, AccessibilityView.Raw);
        void Add(Border swatch, string label)
        {
            swatch.Width = 10;
            swatch.Height = 10;
            swatch.CornerRadius = new CornerRadius(3);
            swatch.VerticalAlignment = VerticalAlignment.Center;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(swatch);
            row.Children.Add(Text(label, 11.5, "NomiInk3"));
            legend.Children.Add(row);
        }
        Add(new Border { Background = Palette("NomiSurface2"), BorderBrush = Palette("NomiAccent"), BorderThickness = new Thickness(3, 0, 0, 0) }, T("legendTask"));
        Add(new Border { Background = Palette("NomiMeet") }, T("legendMeeting"));
        Add(new Border { Background = Palette("NomiSageSoft") }, T("legendPause"));
        Add(new Border { Background = Hatch(), BorderBrush = Palette("NomiSand"), BorderThickness = new Thickness(1) }, T("legendOver"));
        return legend;
    }

    private FrameworkElement FilHost(List<DaySeg> segs, DaySeg? heroSeg, DateTimeOffset now, IReadOnlyList<WorkTask> plan, double over)
    {
        var day = profile.Day;
        var date = new DateTimeOffset(now.Date, now.Offset);
        var dayEnd = date + day.End;
        var first = segs.Select(item => item.From).Append(date + day.Start).Min();
        var start = date.AddHours(Math.Floor(Math.Max(0, (first - date).TotalHours)));
        var lastTo = segs.Select(item => item.To).Append(dayEnd.AddMinutes(90)).Max();
        var end = date.AddHours(Math.Min(24, Math.Ceiling((lastTo - date).TotalHours)));
        var stack = new StackPanel();
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(0, 0, 0, 14) };
        var title = Text(T("dayThread"), tier.Body);
        title.FontWeight = FontWeights.SemiBold;
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
        head.Children.Add(title);
        var hint = Text(T("filHint"), tier.Label, "NomiInk3");
        hint.VerticalAlignment = VerticalAlignment.Bottom;
        hint.Margin = new Thickness(0, 0, 0, 1);
        head.Children.Add(hint);
        stack.Children.Add(head);
        var track = new Canvas { Height = 72, Margin = new Thickness(0, 12, 0, 22) };
        void Lay(double width)
        {
            track.Children.Clear();
            if (width <= 0) return;
            var clock = Now;
            var span = Math.Max(1, (end - start).TotalMinutes);
            double X(DateTimeOffset at) => Math.Clamp((at - start).TotalMinutes / span, 0, 1) * width;
            void Put(UIElement element, double left, double top)
            {
                Canvas.SetLeft(element, left);
                Canvas.SetTop(element, top);
                track.Children.Add(element);
            }
            var infinite = new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity);
            if (clock > start)
                Put(new Border { Width = X(clock), Height = 100, CornerRadius = new CornerRadius(10, 0, 0, 10), Background = Tint("NomiInk", 0.045), IsHitTestVisible = false }, 0, -22);
            if (dayEnd < end && !HighContrast)
                Put(new Border { Width = Math.Max(0, width - X(dayEnd)), Height = 68, CornerRadius = new CornerRadius(10), Background = Hatch(), IsHitTestVisible = false }, X(dayEnd), 2);
            Put(new Border { Width = width, Height = 2, CornerRadius = new CornerRadius(1), Background = Palette("NomiLine") }, 0, 35);
            var hourly = NumberMode == NumberModes.Figures;
            (DateTimeOffset At, string Text)[] marks = hourly
                ? Enumerable.Range(0, (int)(end - start).TotalHours + 1).Select(hour => (start.AddHours(hour), HourMark(start.AddHours(hour)))).ToArray()
                : [(date + day.Start, T("axisMorning")), (date + day.LunchStart, T("axisNoon")), (date + day.LunchEnd, T("axisAfternoon"))];
            foreach (var (at, label) in marks)
            {
                if (at < start || at > end) continue;
                var mark = Text(label, 11, "NomiInk3");
                if (hourly) mark.FontFamily = Mono;
                mark.FontWeight = FontWeights.Medium;
                mark.Measure(infinite);
                var size = mark.DesiredSize.Width;
                Put(mark, Math.Clamp(X(at) - size / 2, 0, Math.Max(0, width - size)), -22);
            }
            if (dayEnd > start && dayEnd < end)
            {
                var x = X(dayEnd);
                Put(new Line { X1 = 0, Y1 = 0, X2 = 0, Y2 = 84, Stroke = Palette("NomiSand"), StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 3, 2 } }, x, -6);
                Put(Text(T("axisEnd"), 11, "NomiSand"), x + 5, 82);
            }
            foreach (var item in segs.Where(item => item.To > start && item.From < end))
                Put(Segment(item, heroSeg is not null && item.Kind == "task" && item.Task == heroSeg.Task, Math.Max(4, X(item.To) - X(item.From) - 3), clock), X(item.From), 8);
            if (clock > start && clock < end)
            {
                var x = X(clock);
                if (!HighContrast) Put(new Border { Width = 8, Height = 110, CornerRadius = new CornerRadius(4), Background = Tint("NomiLumiere", 0.35), IsHitTestVisible = false }, x - 4, -30);
                var line = new Border { Width = 2, Height = 110, CornerRadius = new CornerRadius(1), Background = Palette("NomiAccent") };
                AutomationProperties.SetName(line, $"{T("todayNow")} · {At(clock)}");
                Put(line, x - 1, -30);
                var pillText = Text(At(clock), 11, "NomiAccentInk");
                pillText.FontWeight = FontWeights.SemiBold;
                pillText.FontFamily = Mono;
                var pill = new Border { Background = Palette("NomiAccent"), Padding = new Thickness(7, 2, 7, 2), Child = pillText };
                AutomationProperties.SetAccessibilityView(pill, AccessibilityView.Raw);
                pill.Measure(infinite);
                pill.CornerRadius = new CornerRadius(pill.DesiredSize.Height / 2);
                Put(pill, Math.Clamp(x - pill.DesiredSize.Width / 2, 0, Math.Max(0, width - pill.DesiredSize.Width)), -34 - pill.DesiredSize.Height);
            }
            if (!segs.Any(item => item.Kind is "task" or "meet" or "done"))
            {
                var empty = Text(T("filEmpty"), tier.Label, "NomiInk3");
                empty.TextWrapping = TextWrapping.WrapWholeWords;
                empty.MaxWidth = width * 0.45;
                empty.Measure(infinite);
                Put(empty, width - empty.DesiredSize.Width, 20);
            }
        }
        track.SizeChanged += (_, args) => { if (Math.Abs(args.NewSize.Width - args.PreviousSize.Width) > 0.5) Lay(args.NewSize.Width); };
        filRelay = () => { if (!FocusInside(track)) Lay(track.ActualWidth); };
        stack.Children.Add(track);
        stack.Children.Add(Legend());
        var card = new Border { Child = stack, CornerRadius = new CornerRadius(14), Padding = new Thickness(22, 20, 22, 18), Background = Palette("NomiSurface"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1) };
        Mark(card, "DayPlan", T("dayThread"));
        if (plan.Count > 0)
        {
            var menu = new MenuFlyout();
            var derail = new MenuFlyoutItem { Text = T("rescue"), Icon = new FontIcon { Glyph = "\uE7BA" } };
            AutomationProperties.SetAutomationId(derail, "DayRescue");
            derail.Click += (_, _) => ProposeRescue();
            menu.Items.Add(derail);
            card.ContextFlyout = menu;
        }
        var host = new Grid();
        host.Children.Add(card);
        if (Galet(now) is { } galet) host.Children.Add(galet);
        return host;
    }

    private FrameworkElement Segment(DaySeg item, bool lit, double size, DateTimeOffset clock)
    {
        var minutes = (item.To - item.From).TotalMinutes;
        var block = new Border { Width = size, Height = 56, CornerRadius = new CornerRadius(10), Padding = minutes <= 15 ? new Thickness(0) : new Thickness(9, 8, 9, 8) };
        if (item.Kind is "meet" or "pause")
        {
            block.Background = Palette(item.Kind == "meet" ? "NomiMeet" : "NomiSageSoft");
            block.BorderBrush = Palette("NomiInk");
            block.BorderThickness = new Thickness(HighContrast ? 1 : 0);
        }
        else
        {
            block.Background = Palette(lit ? "NomiSurface" : "NomiSurface2");
            var edge = ColorOf(lit ? "NomiLumiere" : "NomiAccent");
            var rest = lit ? edge : ColorOf("NomiLineStrong");
            var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new(0, 0), EndPoint = new(size, 0) };
            var cut = Math.Min(1, 3 / size);
            brush.GradientStops.Add(new GradientStop { Color = edge, Offset = 0 });
            brush.GradientStops.Add(new GradientStop { Color = edge, Offset = cut });
            brush.GradientStops.Add(new GradientStop { Color = rest, Offset = cut });
            brush.GradientStops.Add(new GradientStop { Color = rest, Offset = 1 });
            block.BorderBrush = HighContrast ? Palette(lit ? "NomiLumiere" : "NomiAccent") : brush;
            block.BorderThickness = new Thickness(3, 1, 1, 1);
            if (item.Kind == "done") block.Opacity = 0.5;
        }
        if (minutes > 15)
        {
            var content = new StackPanel { Spacing = 1 };
            var name = Text(item.Title, 12, item.Kind == "meet" ? "NomiMeetInk" : "NomiInk");
            name.FontWeight = FontWeights.SemiBold;
            name.TextWrapping = TextWrapping.NoWrap;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            if (item.Kind == "done") name.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
            content.Children.Add(name);
            if (minutes > 30)
            {
                var time = Text(At(item.From), 10.5, "NomiInk3");
                time.FontFamily = Mono;
                time.TextWrapping = TextWrapping.NoWrap;
                content.Children.Add(time);
            }
            block.Child = content;
        }
        var spoken = $"{item.Title} · {Readable.Span(item.From, item.To, clock, NumberMode, language, profile.Day)}";
        ToolTipService.SetToolTip(block, spoken);
        AutomationProperties.SetName(block, spoken);
        if (!lit || HighContrast) return block;
        var host = new Grid();
        host.Children.Add(new Border { CornerRadius = new CornerRadius(14), Margin = new Thickness(-4), Background = Tint("NomiLumiere", 0.18), IsHitTestVisible = false });
        host.Children.Add(block);
        Canvas.SetZIndex(host, 2);
        return host;
    }

    private UIElement? Galet(DateTimeOffset now)
    {
        var suggestions = board.Suggestions(now);
        suggestionSignature = string.Join('|', suggestions.Select(item => item.Id));
        if (suggestions.Count == 0 || Busy) return null;
        var suggestion = suggestions[0];
        var stack = new StackPanel();
        var card = new Border
        {
            Width = 340, CornerRadius = new CornerRadius(18), Padding = new Thickness(16, 14, 14, 12), Child = stack,
            Background = Palette("NomiGlassStrong"), BorderBrush = Palette("NomiGlassEdge"), BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top
        };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 6) };
        head.Children.Add(OrbDot(16));
        var title = Text(T("galetTitle"), tier.Label);
        title.FontWeight = FontWeights.SemiBold;
        head.Children.Add(title);
        stack.Children.Add(head);
        var said = Text(SuggestionText(suggestion), tier.Label, "NomiInk2");
        said.TextWrapping = TextWrapping.WrapWholeWords;
        said.LineHeight = Line(tier.Label, 1.45);
        stack.Children.Add(said);
        var why = Text(T("galetWhy"), 12, "NomiInk3");
        why.Margin = new Thickness(0, 4, 0, 0);
        stack.Children.Add(why);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 12, 0, 0) };
        var apply = Primary(SuggestionAction(suggestion), $"Suggestion_{suggestion.Kind}");
        AutomationProperties.SetName(apply, $"{SuggestionAction(suggestion)} : {SuggestionText(suggestion)}");
        apply.Click += async (_, _) =>
        {
            Learn(suggestion, true);
            if (suggestion.Kind == "split")
            {
                OpenSheet(suggestion.TaskId);
                await SplitTask(suggestion.TaskId);
                return;
            }
            var before = JsonSerializer.Serialize(board.Tasks);
            board.Apply(suggestion, Now);
            ShowToast(T("suggestionApplied"), T("todayUndo"), () =>
            {
                var saved = JsonSerializer.Deserialize<List<WorkTask>>(before) ?? [];
                board.Tasks.Clear();
                board.Tasks.AddRange(saved);
                board.Save();
                ShowToast(T("todayUndone"), null, null);
                Refresh();
            });
            Refresh();
        };
        var dismiss = Chip(T("dismiss"), "NomiChip");
        AutomationProperties.SetName(dismiss, $"{T("dismiss")} : {SuggestionText(suggestion)}");
        dismiss.Click += (_, _) => { Learn(suggestion, false); Depart(card, Refresh); };
        foreach (var button in new[] { apply, dismiss })
        {
            button.Padding = new Thickness(12, 6, 12, 6);
            button.FontSize = tier.Label;
            buttons.Children.Add(button);
        }
        stack.Children.Add(buttons);
        if (!HighContrast)
        {
            card.Shadow = (Shadow)Application.Current.Resources["NomiShadow"];
            card.Translation = new System.Numerics.Vector3(0, 0, 24);
        }
        card.SizeChanged += (_, args) => card.Margin = new Thickness(0, 26 - args.NewSize.Height, 20, 0);
        Canvas.SetZIndex(card, 10);
        Mark(card, "Suggestions", T("suggestions"));
        Reveal(card, 14, 200);
        return card;
    }
}
