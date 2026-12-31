using System.Globalization;
using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace Nomi;

public sealed partial class MainWindow
{
    private readonly TaskBoard board = new();
    private readonly List<(TextBlock Text, ProgressBar? Bar, string TaskId)> liveTimers = [];
    private readonly List<(TextBlock Text, ProgressBar? Bar, string TaskId)> companionTimers = [];
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? ticker;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? toastTimer;
    private Action? toastAction;
    private string? boardSpace;
    private string? sheetTaskId;
    private string suggestionSignature = "";
    private CancellationTokenSource? splitting;
    private IReadOnlyList<WorkStep> proposedSteps = [];
    private int tick;

    private static readonly TimeSpan clockShift =
        Environment.GetEnvironmentVariable("NOMI_CLOCK") is { Length: > 0 } clock
        && DateTimeOffset.TryParse(clock, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var at)
            ? at - DateTimeOffset.Now
            : TimeSpan.Zero;

    private DateTimeOffset Now => DateTimeOffset.Now + clockShift;

    private string ColumnName(string column) => column switch
    {
        Columns.Doing => T("colDoing"),
        Columns.Review => T("colReview"),
        Columns.Done => T("colDone"),
        _ => T("colTodo")
    };

    private bool figuresPeek;

    private string NumberMode => figuresPeek ? NumberModes.Figures : profile.Numbers;

    private string AdaptiveInstruction() => string.Join(" ", new[]
    {
        Readable.Instruction(profile.Numbers, language),
        profile.Corrections.Count > 0 ? $"Notes from the user about how they work, to respect when relevant: {string.Join(" / ", profile.Corrections)}." : ""
    }.Where(part => part.Length > 0));

    private string Minutes(double minutes) => Readable.Duration(minutes, NumberMode, language);

    private string At(DateTimeOffset time) => Readable.Clock(time, Now, NumberMode, language, profile.Day);

    private static string Clock(double seconds)
    {
        var total = (int)Math.Max(0, seconds);
        return total >= 3600 ? $"{total / 3600}:{total / 60 % 60:00}:{total % 60:00}" : $"{total / 60:00}:{total % 60:00}";
    }

    private string SpaceName(string? space) =>
        Current.Contexts.FirstOrDefault(item => item.Id == space)?.Title ?? T("allSpaces");

    private void StartTicker()
    {
        ticker = DispatcherQueue.CreateTimer();
        ticker.Interval = TimeSpan.FromSeconds(1);
        ticker.Tick += (_, _) => Tick();
        ticker.Start();
    }

    private void Tick()
    {
        tick++;
        var now = Now;
        UpdateBeam();
        foreach (var (text, bar, id) in liveTimers.Concat(companionTimers))
        {
            var task = board.Find(id);
            if (task is null) continue;
            var spent = task.Spent(now);
            text.Text = Clock(spent);
            if (bar is not null && task.Estimate > 0) bar.Value = Math.Min(100, spent / 60 / task.Estimate * 100);
        }
        if (focusState != "idle") UpdateFocusPill();
        if (tick % 30 != 0) return;
        UpdateDaylight();
        if (view == "today") filRelay?.Invoke();
        CheckRoutines();
        CheckReminders();
        _ = RefreshAgenda(false);
        _ = CheckForUpdates(false);
        var ids = board.Suggestions(now).Select(item => item.Id).ToArray();
        var signature = string.Join('|', ids);
        if (signature == suggestionSignature) return;
        var fresh = ids.Except(suggestionSignature.Split('|')).Any();
        suggestionSignature = signature;
        nomiProposing = ids.Length > 0 && view != "today" && (nomiProposing || fresh);
        UpdateLisiere();
        if (FocusInside(CompanionBody)) return;
        BuildCompanion();
        if (view == "today" && !FocusInside(TodayBody)) BuildToday();
    }

    private bool FocusInside(DependencyObject container)
    {
        var focused = FocusManager.GetFocusedElement(Root.XamlRoot) as DependencyObject;
        while (focused is not null)
        {
            if (focused == container) return true;
            focused = VisualTreeHelper.GetParent(focused);
        }
        return false;
    }

    private static void Capsule(FrameworkElement element)
    {
        element.SizeChanged += (_, args) =>
        {
            var radius = new CornerRadius(Math.Floor(args.NewSize.Height) / 2);
            if (element is Border border) border.CornerRadius = radius;
            else if (element is Control control) control.CornerRadius = radius;
        };
    }

    private static void Mark(Border card, string id, string? name = null)
    {
        if (card.Child is not Region region)
        {
            var content = card.Child;
            card.Child = null;
            region = new Region();
            if (content is not null) region.Children.Add(content);
            card.Child = region;
        }
        AutomationProperties.SetAutomationId(region, id);
        if (name is not null) AutomationProperties.SetName(region, name);
    }

    private Border Glass(UIElement child, double padding = 18, bool raised = false)
    {
        var card = new Border
        {
            Style = (Style)Application.Current.Resources["NomiCard"],
            Padding = new Thickness(padding),
            Child = child
        };
        if (raised)
        {
            card.Shadow = (Shadow)Application.Current.Resources["NomiShadow"];
            card.Translation = new Vector3(0, 0, 14);
        }
        return card;
    }

    private TextBlock Heading(string value, double size = 0)
    {
        if (size <= 0) size = tier.Title;
        var heading = Text(value, size);
        heading.FontWeight = FontWeights.SemiBold;
        heading.CharacterSpacing = -10;
        heading.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        heading.LineHeight = Math.Round(size * 1.15);
        AutomationProperties.SetHeadingLevel(heading, size >= tier.Title ? AutomationHeadingLevel.Level1 : AutomationHeadingLevel.Level2);
        return heading;
    }

    private TextBlock Eyebrow(string value)
    {
        var text = Text(value.ToUpper(CultureInfo.CurrentCulture), tier.Small, "NomiInk3");
        text.CharacterSpacing = 60;
        text.FontWeight = FontWeights.SemiBold;
        return text;
    }

    private Button Chip(string label, string style = "NomiChip", string? glyph = null, string? automation = null)
    {
        object content = label;
        if (glyph is not null)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 12 });
            row.Children.Add(new TextBlock { Text = label });
            content = row;
        }
        var button = new Button { Content = content, Style = (Style)Application.Current.Resources[style] };
        AutomationProperties.SetName(button, label);
        if (automation is not null) AutomationProperties.SetAutomationId(button, automation);
        Springy(button, 1.03f);
        return button;
    }

    private Button Primary(string label, string? automation = null)
    {
        var button = Chip(label, "NomiPrimary", null, automation);
        var accent = ((SolidColorBrush)Palette("NomiAccent")).Color;
        var hover = Dark ? Blend(accent, 0.12, Colors.White) : Blend(accent, 0.12, Colors.Black);
        button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(hover);
        button.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(hover);
        button.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(hover);
        button.Resources["ButtonForegroundPointerOver"] = Palette("NomiAccentInk");
        button.Resources["ButtonForegroundPressed"] = Palette("NomiAccentInk");
        return button;
    }

    private Border Pill(string value, string background = "NomiSurface2", string ink = "NomiInk2")
    {
        var pill = new Border
        {
            Background = Palette(background),
            Padding = new Thickness(8, 2, 8, 3),
            Child = new TextBlock { Text = value, FontSize = 11, Foreground = Palette(ink) }
        };
        Capsule(pill);
        return pill;
    }

    private void FocusQuickAdd() => OpenPalette();

    private void Move(WorkTask task, string column, double? order = null)
    {
        var running = task.RunningSince is not null;
        var wasDone = task.Column == Columns.Done;
        board.Move(task, column, Now);
        if (column == Columns.Doing) board.Start(task, Now);
        if (order is { } value) { task.Order = value; board.Save(); }
        if (column == Columns.Done && !wasDone) Chime("done");
        if (column == Columns.Done && task.Origin != "routine") CheckRoutines(Triggers.TaskDone);
        if (column != Columns.Done || !running) return;
        var finished = string.Format(CultureInfo.CurrentCulture, T("taskFinished"), task.Title, Minutes(task.SpentSeconds / 60));
        var next = profile.Chain
            ? board.Tasks.Where(item => item.Column == Columns.Todo).OrderBy(item => item.Due ?? DateTimeOffset.MaxValue).ThenBy(item => item.Order).FirstOrDefault()
            : null;
        if (next is null) ShowToast(finished, null, null);
        else ShowToast(finished, string.Format(CultureInfo.CurrentCulture, T("chainNext"), next.Title), () => { Move(next, Columns.Doing); Refresh(); });
    }

    // Board

    private void BuildBoard()
    {
        BoardHeader.Children.Clear();
        BoardHeader.ColumnDefinitions.Clear();
        BoardHeader.RowDefinitions.Clear();
        BoardHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        BoardHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        BoardPanel.RowSpacing = tier.Gap;
        BoardPanel.Padding = new Thickness(0);
        BoardColumns.ColumnSpacing = tier.Gap;
        var titles = new StackPanel();
        titles.Children.Add(Heading(T("board")));
        var sub = Text(T("boardIntro"), tier.Body, "NomiInk2");
        sub.Margin = new Thickness(0, 6, 0, 0);
        sub.TextWrapping = TextWrapping.WrapWholeWords;
        titles.Children.Add(sub);
        BoardHeader.Children.Add(titles);
        AutomationProperties.SetHelpText(BoardColumns, T("boardIntro"));
        var total = Columns.All.Sum(column => board.Column(column, boardSpace).Count());
        var count = Text(string.Format(CultureInfo.CurrentCulture, T("boardCount"), total), tier.Label, "NomiInk3");
        count.FontFamily = Mono;
        count.VerticalAlignment = VerticalAlignment.Bottom;
        count.Margin = new Thickness(16, 0, 0, 4);
        AutomationProperties.SetAutomationId(count, "BoardCount");
        Grid.SetColumn(count, 1);
        BoardHeader.Children.Add(count);

        BoardColumns.Children.Clear();
        BoardColumns.ColumnDefinitions.Clear();
        liveTimers.Clear();
        for (var index = 0; index < Columns.All.Length; index++)
        {
            BoardColumns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var lane = BuildLane(Columns.All[index]);
            Grid.SetColumn(lane, index);
            BoardColumns.Children.Add(lane);
            Reveal(lane, 12, index * 40);
        }
    }

    private Border BuildLane(string column)
    {
        var tasks = board.Column(column, boardSpace).ToArray();
        var lane = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(12), MinHeight = 420, VerticalAlignment = VerticalAlignment.Top, BorderThickness = new Thickness(1) };
        void Cold()
        {
            lane.Background = HighContrast ? Palette("NomiSurface2") : Tint("NomiInk", 0.025);
            lane.BorderBrush = HighContrast ? Palette("NomiLine") : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        }
        void Hot()
        {
            if (HighContrast) { lane.BorderBrush = Palette("NomiLumiere"); return; }
            lane.Background = Tint("NomiLumiere", 0.14);
            lane.BorderBrush = Tint("NomiLumiere", 0.55);
        }
        Cold();
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var head = new TextBlock
        {
            FontSize = tier.Label, FontWeight = FontWeights.SemiBold, Foreground = Palette("NomiInk3"), Margin = new Thickness(4, 2, 4, 12),
            TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis
        };
        head.Inlines.Add(new Run { Text = ColumnName(column) + " " });
        head.Inlines.Add(new Run { Text = $"{tasks.Length}", FontFamily = Mono, FontWeight = FontWeights.Medium });
        AutomationProperties.SetName(head, $"{ColumnName(column)}, {tasks.Length}");
        AutomationProperties.SetHeadingLevel(head, AutomationHeadingLevel.Level2);
        grid.Children.Add(head);

        var list = new ListView
        {
            SelectionMode = ListViewSelectionMode.None,
            IsItemClickEnabled = true,
            CanDragItems = true,
            AllowDrop = true,
            Tag = column,
            Padding = new Thickness(0),
            MinHeight = 80
        };
        AutomationProperties.SetName(list, ColumnName(column));
        AutomationProperties.SetAutomationId(list, $"Lane_{column}");
        list.ItemContainerStyle = LaneItemStyle();
        foreach (var task in tasks) list.Items.Add(TaskItem(task));
        if (tasks.Length == 0)
        {
            var empty = Text(column switch
            {
                Columns.Doing => T("laneDoingEmpty"),
                Columns.Review => T("laneReviewEmpty"),
                Columns.Done => T("laneDoneEmpty"),
                _ => T("laneTodoEmpty")
            }, 12, "NomiInk3");
            empty.Margin = new Thickness(6, 8, 6, 0);
            empty.IsHitTestVisible = false;
            Grid.SetRow(empty, 1);
            grid.Children.Add(empty);
        }
        list.ItemClick += (_, args) => { if (args.ClickedItem is ListViewItem { Tag: string id }) OpenSheet(id); };
        list.DragItemsStarting += (_, args) =>
        {
            if (args.Items.FirstOrDefault() is not ListViewItem { Tag: string id }) { args.Cancel = true; return; }
            args.Data.SetText(id);
            args.Data.RequestedOperation = DataPackageOperation.Move;
        };
        list.DragOver += (_, args) =>
        {
            args.AcceptedOperation = DataPackageOperation.Move;
            args.DragUIOverride.Caption = ColumnName(column);
            Hot();
        };
        list.DragLeave += (_, _) => Cold();
        list.Drop += async (_, args) =>
        {
            Cold();
            if (!args.DataView.Contains(StandardDataFormats.Text)) return;
            var deferral = args.GetDeferral();
            var id = await args.DataView.GetTextAsync();
            deferral.Complete();
            var task = board.Find(id);
            if (task is null) return;
            var position = args.GetPosition(list).Y;
            var ordered = board.Column(column, boardSpace).Where(item => item != task).ToArray();
            var before = 0;
            for (var index = 0; index < list.Items.Count; index++)
            {
                if (list.ContainerFromIndex(index) is not ListViewItem container || container.Tag as string == id) continue;
                var top = container.TransformToVisual(list).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;
                if (position > top + container.ActualHeight / 2) before++;
            }
            before = Math.Min(before, ordered.Length);
            var order = ordered.Length == 0 ? 1
                : before == 0 ? ordered[0].Order - 1
                : before >= ordered.Length ? ordered[^1].Order + 1
                : (ordered[before - 1].Order + ordered[before].Order) / 2;
            Move(task, column, order);
            BuildBoard();
            BuildRail();
            BuildCompanion();
            FocusTask(id);
        };
        Grid.SetRow(list, 1);
        grid.Children.Add(list);
        lane.Child = grid;
        return lane;
    }

    private string DueLabel(DateTimeOffset due, DateTimeOffset now)
    {
        var wholeDay = due.TimeOfDay == profile.DayEnd || due.TimeOfDay == TimeSpan.Zero;
        if (due.Date == now.Date) return wholeDay ? T("today").ToLower(CultureInfo.CurrentCulture) : At(due);
        if (due.Date == now.Date.AddDays(1)) return wholeDay ? T("cardTomorrow") : $"{T("cardTomorrow")} {At(due)}";
        if (due.Date > now.Date && due.Date < now.Date.AddDays(7)) return due.ToString("dddd", Languages.Get(language).Culture);
        return Languages.Get(language).MonthDay(due, true);
    }

    private static Style LaneItemStyle()
    {
        var style = new Style(typeof(ListViewItem));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 8)));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 0d));
        style.Setters.Add(new Setter(Control.CornerRadiusProperty, new CornerRadius(Tokens.RadiusControl)));
        return style;
    }

    private void FocusTask(string id)
    {
        foreach (var lane in BoardColumns.Children.OfType<Border>())
        {
            if (lane.Child is not Grid grid) continue;
            foreach (var list in grid.Children.OfType<ListView>())
                foreach (var item in list.Items.OfType<ListViewItem>())
                    if (item.Tag as string == id)
                    {
                        list.ScrollIntoView(item);
                        item.Focus(FocusState.Programmatic);
                        return;
                    }
        }
    }

    private ListViewItem TaskItem(WorkTask task)
    {
        var now = Now;
        var running = task.RunningSince is not null;
        var body = new StackPanel { Spacing = 8 };
        var top = new Grid { ColumnSpacing = 8 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = Text(task.Title, tier.Body);
        title.FontWeight = FontWeights.SemiBold;
        title.MaxLines = 3;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        if (task.Column == Columns.Done) title.Foreground = Palette("NomiInk3");
        top.Children.Add(title);
        if (task.Origin != "manual")
        {
            var badge = Pill(task.Origin == "vision" ? T("fromScreen") : "Nomi", "NomiAccentSoft", "NomiAccent");
            badge.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(badge, 1);
            top.Children.Add(badge);
        }
        body.Children.Add(top);
        body.Spacing = 0;
        title.Margin = new Thickness(0, 0, 0, 6);
        title.LineHeight = Line(tier.Body, 1.3);
        var finished = task.Column == Columns.Done;
        if (finished) title.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
        var meta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var length = Text(task.Estimate > 0 ? Minutes(task.Estimate) : "—", 12, finished ? "NomiInk3" : "NomiInk");
        length.FontFamily = Mono;
        length.FontWeight = FontWeights.Medium;
        if (finished) length.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
        meta.Children.Add(length);
        var overdue = !finished && task.Due is { } limit && limit < now;
        var when = finished ? T("cardDone") : task.Due is { } due ? DueLabel(due, now) : null;
        if (!finished && task.Column == Columns.Review && when is not null) when = string.Format(CultureInfo.CurrentCulture, T("cardFollowUp"), when);
        if (when is not null) meta.Children.Add(Text(overdue ? $"{T("late")} · {when}" : when, 12, overdue ? "NomiAccent" : "NomiInk2"));
        body.Children.Add(meta);
        if (task.Space is { Length: > 0 } space)
        {
            var tag = new Border
            {
                Padding = new Thickness(8, 1, 8, 1), Background = Palette("NomiSurface2"),
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0),
                Child = Text(Current.Contexts.FirstOrDefault(item => item.Id == space)?.Title ?? space, 11.5, "NomiInk3")
            };
            Capsule(tag);
            body.Children.Add(tag);
        }
        if (task.Steps.Count > 0)
        {
            var steps = new ProgressBar { Maximum = task.Steps.Count, Value = task.StepsDone, Height = 3, MinHeight = 3, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 8, 0, 0) };
            AutomationProperties.SetName(steps, $"{T("steps")} {task.StepsDone}/{task.Steps.Count}");
            body.Children.Add(steps);
        }
        var card = new Border
        {
            Style = (Style)Application.Current.Resources["NomiTaskCard"],
            Child = body,
            BorderBrush = Palette("NomiLine")
        };
        var item = new ListViewItem { Content = card, Tag = task.Id };
        AutomationProperties.SetAutomationId(item, $"Task_{task.Id}");
        AutomationProperties.SetName(item, $"{task.Title}, {ColumnName(task.Column)}, ≈ {Minutes(task.Estimate)}{(running ? $", {T("running")}" : "")}");
        AutomationProperties.SetHelpText(item, T("taskKeysHelp"));
        item.PreviewKeyDown += (_, args) =>
        {
            var alt = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu).HasFlag(CoreVirtualKeyStates.Down);
            if (!alt || args.Key is not (VirtualKey.Left or VirtualKey.Right)) return;
            args.Handled = true;
            var index = Array.IndexOf(Columns.All, task.Column) + (args.Key == VirtualKey.Right ? 1 : -1);
            if (index < 0 || index >= Columns.All.Length) return;
            Move(task, Columns.All[index]);
            BuildBoard();
            BuildRail();
            BuildCompanion();
            FocusTask(task.Id);
            ShowToast(string.Format(CultureInfo.CurrentCulture, T("taskMoved"), task.Title, ColumnName(task.Column)), null, null);
        };
        item.ContextFlyout = TaskMenu(task);
        Springy(card, 1.015f);
        return item;
    }

    private MenuFlyout TaskMenu(WorkTask task)
    {
        var menu = new MenuFlyout();
        var open = new MenuFlyoutItem { Text = T("open"), Icon = new FontIcon { Glyph = "\uE8A7" } };
        open.Click += (_, _) => OpenSheet(task.Id);
        menu.Items.Add(open);
        var timer = new MenuFlyoutItem
        {
            Text = task.RunningSince is null ? T("startTimer") : T("pauseTimer"),
            Icon = new FontIcon { Glyph = task.RunningSince is null ? "\uE768" : "\uE769" }
        };
        timer.Click += (_, _) => { ToggleTimer(task); Refresh(); };
        menu.Items.Add(timer);
        var move = new MenuFlyoutSubItem { Text = T("moveTo") };
        foreach (var column in Columns.All.Where(column => column != task.Column))
        {
            var target = new MenuFlyoutItem { Text = ColumnName(column) };
            target.Click += (_, _) => { Move(task, column); Refresh(); };
            move.Items.Add(target);
        }
        menu.Items.Add(move);
        menu.Items.Add(new MenuFlyoutSeparator());
        var delete = new MenuFlyoutItem { Text = T("delete"), Icon = new FontIcon { Glyph = "\uE74D" } };
        delete.Click += (_, _) => DeleteTask(task);
        menu.Items.Add(delete);
        return menu;
    }

    private void DeleteTask(WorkTask task)
    {
        var copy = task;
        board.Delete(task);
        CloseSheet();
        Refresh();
        ShowToast(string.Format(CultureInfo.CurrentCulture, T("taskDeleted"), copy.Title), T("undo"), () =>
        {
            board.Tasks.Add(copy);
            board.Save();
            Refresh();
        });
    }

    private void ToggleTimer(WorkTask task)
    {
        if (task.RunningSince is null) board.Start(task, Now);
        else board.Pause(task, Now);
    }

    // Today

    private static void Tile(Grid grid, int columns)
    {
        if (grid.ColumnDefinitions.Count == columns) return;
        grid.ColumnDefinitions.Clear();
        grid.RowDefinitions.Clear();
        for (var column = 0; column < columns; column++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var row = 0; row < (grid.Children.Count + columns - 1) / columns; row++)
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var index = 0; index < grid.Children.Count; index++)
        {
            Grid.SetColumn((FrameworkElement)grid.Children[index], index % columns);
            Grid.SetRow((FrameworkElement)grid.Children[index], index / columns);
        }
    }

    private static Control? Find(DependencyObject root, string id)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Control control && AutomationProperties.GetAutomationId(control) == id) return control;
            if (Find(child, id) is { } found) return found;
        }
        return null;
    }

    private static string Short(string value, int length) => value.Length > length ? value[..length].TrimEnd() + "…" : value;

    private string MinutesOf(string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var minutes) ? Minutes(minutes) : value;

    private bool Busy => profile.Calm && (board.Active?.RunningSince is not null || focusState == "watching" || generation is not null);

    private void Learn(Suggestion suggestion, bool accepted)
    {
        var muted = profile.Muted.Contains(suggestion.Kind);
        profile.Record(suggestion.Kind, accepted, accepted ? null : suggestion.Id);
        board.Dismissed.Add(suggestion.Id);
        SaveProfile();
        board.Save();
        if (!accepted && !muted && profile.Muted.Contains(suggestion.Kind)) ShowToast(T("mutedToast"), null, null);
    }

    private string SuggestionText(Suggestion suggestion) => suggestion.Kind switch
    {
        "overrun" => string.Format(CultureInfo.CurrentCulture, T("sugOverrun"), suggestion.Values[0], MinutesOf(suggestion.Values[1]), MinutesOf(suggestion.Values[2]), MinutesOf(suggestion.Values[3])),
        "due" => string.Format(CultureInfo.CurrentCulture, T("sugDue"), suggestion.Values[0],
            board.Tasks.FirstOrDefault(task => task.Id == suggestion.TaskId)?.Due is { } due ? At(due) : suggestion.Values[1]),
        "late" => string.Format(CultureInfo.CurrentCulture, T("sugLate"), suggestion.Values),
        "pace" when NumberMode != NumberModes.Figures => string.Format(CultureInfo.CurrentCulture, T("sugPaceWords"),
            Readable.Pace(double.Parse(suggestion.Values[2], CultureInfo.InvariantCulture), language), suggestion.Values[1]),
        "pace" => string.Format(CultureInfo.CurrentCulture, T(double.Parse(suggestion.Values[2], CultureInfo.InvariantCulture) > 1 ? "sugPaceSlow" : "sugPaceFast"),
            Math.Abs(int.Parse(suggestion.Values[0], CultureInfo.InvariantCulture)), suggestion.Values[1]),
        "overload" => string.Format(CultureInfo.CurrentCulture, T("sugOverload"), suggestion.Values[0], MinutesOf(suggestion.Values[1])),
        "split" => string.Format(CultureInfo.CurrentCulture, T("sugSplit"), suggestion.Values[0], MinutesOf(suggestion.Values[1])),
        "endofday" => string.Format(CultureInfo.CurrentCulture, T("sugEndOfDay"), suggestion.Values[0], suggestion.Values[1]),
        _ => ""
    };

    private string SuggestionAction(Suggestion suggestion) => suggestion.Kind switch
    {
        "overrun" => T("sugOverrunAction"),
        "due" => T("start"),
        "late" or "overload" => T("sugTomorrow"),
        "endofday" => T("start"),
        "pace" => T("sugPaceAction"),
        "split" => T("splitWithNomi"),
        _ => T("apply")
    };

    // Companion

    private Border Inner(string title, UIElement content, string? id = null)
    {
        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(Eyebrow(title));
        stack.Children.Add(content);
        var card = new Border { Style = (Style)Application.Current.Resources["NomiInner"], Child = stack };
        if (id is not null) Mark(card, id, title);
        return card;
    }

    private void BuildCompanion()
    {
        companionTimers.Clear();
        CompanionBody.Children.Clear();
        if (readyRoutine is not null) CompanionBody.Children.Add(Inner(T("routineReady"), RoutineReadyContent(readyRoutine), "RoutineReady"));
        var now = Now;
        var task = board.Active;
        CompanionTitle.Text = T("companionTitle");
        CompanionState.Text = focusState switch
        {
            "watching" => $"{T("focusLive")} · {focusWindow?.Title}",
            "paused" => T("focusPaused"),
            _ => task?.Title ?? T("noActive")
        };
        CompanionState.Foreground = Palette(focusState == "watching" ? "NomiAccent" : "NomiInk3");

        var time = new StackPanel { Spacing = 10 };
        if (task is null)
        {
            time.Children.Add(Text(T("noActiveHelp"), tier.Label, "NomiInk2"));
            var open = Chip(T("openBoard"), "NomiChip", null, "CompanionBoard");
            open.Click += (_, _) => Show("board");
            time.Children.Add(open);
        }
        else
        {
            var title = Text(task.Title, tier.Body);
            title.FontWeight = FontWeights.SemiBold;
            title.MaxLines = 2;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            time.Children.Add(title);
            var remaining = TaskBoard.Remaining(task, now) * board.Pace().Ratio;
            var facts = new Grid { ColumnSpacing = 8 };
            var clock = Text(Clock(task.Spent(now)), tier.Heading, task.RunningSince is null ? "NomiInk2" : "NomiInk");
            clock.FontFamily = (FontFamily)Application.Current.Resources["NomiMono"];
            AutomationProperties.SetAutomationId(clock, "CompanionElapsed");
            var cells = new (string Label, UIElement Value)[]
            {
                (T("elapsed"), clock),
                (T("estimated"), Text(Minutes(task.Estimate), tier.Heading)),
                (T("likelyEnd"), Text(At(now.AddMinutes(remaining)), tier.Heading))
            };
            for (var index = 0; index < cells.Length; index++)
            {
                facts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var cell = new StackPanel { Spacing = 2 };
                cell.Children.Add(Text(cells[index].Label, tier.Small, "NomiInk3"));
                if (cells[index].Value is TextBlock value && value != clock)
                {
                    if (NumberMode == NumberModes.Figures)
                    {
                        value.FontFamily = (FontFamily)Application.Current.Resources["NomiMono"];
                        value.TextWrapping = TextWrapping.NoWrap;
                    }
                    else
                    {
                        value.FontSize = 14;
                        value.FontWeight = FontWeights.SemiBold;
                        value.TextWrapping = TextWrapping.WrapWholeWords;
                    }
                }
                cell.Children.Add(cells[index].Value);
                Grid.SetColumn(cell, index);
                facts.Children.Add(cell);
            }
            time.Children.Add(facts);
            var bar = new ProgressBar { Maximum = 100, Height = 4, MinHeight = 4, Value = task.Estimate > 0 ? Math.Min(100, task.Spent(now) / 60 / task.Estimate * 100) : 0 };
            AutomationProperties.SetName(bar, T("progress"));
            time.Children.Add(bar);
            companionTimers.Add((clock, bar, task.Id));
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var toggle = Chip(task.RunningSince is null ? T("resume") : T("pauseTimer"), "NomiChip", task.RunningSince is null ? "\uE768" : "\uE769", "CompanionToggle");
            toggle.Click += (_, _) => { ToggleTimer(task); Refresh(); };
            buttons.Children.Add(toggle);
            var done = Chip(T("markDone"), "NomiChip", "\uE73E", "CompanionDone");
            done.Click += (_, _) => { Move(task, Columns.Done); Refresh(); };
            buttons.Children.Add(done);
            time.Children.Add(buttons);
        }
        CompanionBody.Children.Add(Inner(T("timeTitle"), time, "CompanionTime"));

        var steps = new StackPanel { Spacing = 2 };
        var openSteps = task?.Steps.Where(step => !step.Done).Take(4).ToArray() ?? [];
        foreach (var step in openSteps)
        {
            var check = new CheckBox { Content = step.Title, FontSize = 13, MinHeight = 28, Padding = new Thickness(6, 4, 0, 0) };
            check.Checked += (_, _) => { step.Done = true; board.Save(); BuildCompanion(); };
            steps.Children.Add(check);
        }
        if (openSteps.Length == 0)
        {
            var upcoming = board.Plan(now).Where(item => item != task).Take(3).ToArray();
            for (var index = 0; index < upcoming.Length; index++)
            {
                var item = upcoming[index];
                var row = new Grid { ColumnSpacing = 10, Padding = new Thickness(0, 4, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var number = Text($"{index + 1}", tier.Small, "NomiInk3");
                number.FontFamily = (FontFamily)Application.Current.Resources["NomiMono"];
                row.Children.Add(number);
                var name = Text(item.Title, tier.Label, "NomiInk2");
                name.MaxLines = 2;
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                Grid.SetColumn(name, 1);
                row.Children.Add(name);
                steps.Children.Add(row);
            }
            if (upcoming.Length == 0) steps.Children.Add(Text(T("planEmpty"), tier.Label, "NomiInk3"));
        }
        CompanionBody.Children.Add(Inner(T("nextSteps"), steps, "CompanionSteps"));
        if (task is { Column: Columns.Doing } started && draftTaskId != started.Id && (inference.Ready || inference.HasModel))
        {
            var offer = Chip(T("draftOffer"), "NomiGhost", "", "CompanionDraft");
            offer.Click += async (_, _) => { OpenSheet(started.Id); await WriteFirstStep(started.Id); };
            CompanionBody.Children.Add(offer);
        }

        var context = new StackPanel { Spacing = 6 };
        if (insight is not null)
        {
            var name = Text(insight.Task, tier.Label);
            name.FontWeight = FontWeights.SemiBold;
            context.Children.Add(name);
            if (insight.Place.Length > 0) context.Children.Add(Text(insight.Place, tier.Small, "NomiInk3"));
            if (insight.Check.Length > 0) context.Children.Add(Text($"{T("toVerify")} : {insight.Check}", tier.Label, "NomiAccent"));
        }
        else context.Children.Add(Text(T("contextEmpty"), tier.Label, "NomiInk3"));
        CompanionBody.Children.Add(Inner(T("understood"), context, "CompanionContext"));
    }

    // Sheet

    private void OpenSheet(string id)
    {
        var task = board.Find(id);
        if (task is null) return;
        sheetTaskId = id;
        proposedSteps = [];
        BuildSheet(task);
        SheetOverlay.Visibility = Visibility.Visible;
        if (motion)
        {
            var transform = new TranslateTransform();
            SheetCard.RenderTransform = transform;
            var story = new Storyboard();
            story.Children.Add(Animate(SheetCard, "Opacity", 0, 1, 180));
            story.Children.Add(Animate(transform, "X", 36, 0, 260));
            story.Begin();
        }
    }

    private void CloseSheet()
    {
        if (SheetOverlay.Visibility != Visibility.Visible) return;
        splitting?.Cancel();
        ResetDraft();
        SheetOverlay.Visibility = Visibility.Collapsed;
        var id = sheetTaskId;
        sheetTaskId = null;
        Refresh();
        if (id is not null && view == "board") FocusTask(id);
    }

    private void SheetScrimTapped(object sender, TappedRoutedEventArgs args) => CloseSheet();

    private void SheetCardTapped(object sender, TappedRoutedEventArgs args) => args.Handled = true;

    private void SheetKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key != VirtualKey.Escape) return;
        args.Handled = true;
        CloseSheet();
    }

    private void BuildSheet(WorkTask task)
    {
        SheetBody.Children.Clear();
        var head = new Grid();
        head.Children.Add(Eyebrow($"{T("task")} · {ColumnName(task.Column)}"));
        var close = new Button { Content = new FontIcon { Glyph = "\uE711", FontSize = 12 }, Style = (Style)Application.Current.Resources["NomiGhost"], HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(8) };
        AutomationProperties.SetName(close, T("close"));
        AutomationProperties.SetAutomationId(close, "SheetClose");
        close.Click += (_, _) => CloseSheet();
        head.Children.Add(close);
        SheetBody.Children.Add(head);

        var title = new TextBox { Text = task.Title, FontSize = 18, TextWrapping = TextWrapping.Wrap, AcceptsReturn = false, BorderThickness = new Thickness(0, 0, 0, 1) };
        AutomationProperties.SetName(title, T("taskTitle"));
        AutomationProperties.SetAutomationId(title, "SheetTitle");
        title.LostFocus += (_, _) =>
        {
            if (title.Text.Trim().Length == 0) { title.Text = task.Title; return; }
            task.Title = title.Text.Trim();
            board.Save();
        };
        SheetBody.Children.Add(title);

        var columns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (var column in Columns.All)
        {
            var toggle = new ToggleButton { Content = ColumnName(column), IsChecked = task.Column == column, Style = (Style)Application.Current.Resources["NomiChipToggle"] };
            Capsule(toggle);
            AutomationProperties.SetAutomationId(toggle, $"SheetColumn_{column}");
            toggle.Click += (_, _) => { Move(task, column); BuildSheet(task); };
            columns.Children.Add(toggle);
        }
        SheetBody.Children.Add(Field(T("status"), columns));

        var numbers = new Grid { ColumnSpacing = 10 };
        numbers.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        numbers.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var estimate = new NumberBox { Value = task.Estimate, Minimum = 5, Maximum = 960, SmallChange = 5, LargeChange = 15, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
        AutomationProperties.SetName(estimate, T("estimateMinutes"));
        AutomationProperties.SetAutomationId(estimate, "SheetEstimate");
        estimate.ValueChanged += (_, args) =>
        {
            if (double.IsNaN(args.NewValue)) return;
            task.Estimate = (int)Math.Clamp(args.NewValue, 5, 960);
            board.Save();
        };
        numbers.Children.Add(Field(T("estimateMinutes"), estimate));
        var space = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        space.Items.Add(T("allSpaces"));
        foreach (var context in Current.Contexts) space.Items.Add(context.Title);
        space.SelectedIndex = Array.FindIndex(Current.Contexts, context => context.Id == task.Space) + 1;
        AutomationProperties.SetName(space, T("space"));
        space.SelectionChanged += (_, _) =>
        {
            task.Space = space.SelectedIndex <= 0 ? null : Current.Contexts[space.SelectedIndex - 1].Id;
            board.Save();
        };
        var spaceField = Field(T("space"), space);
        Grid.SetColumn(spaceField, 1);
        numbers.Children.Add(spaceField);
        SheetBody.Children.Add(numbers);

        var dueRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var date = new CalendarDatePicker { Date = task.Due, PlaceholderText = T("noDue"), MinWidth = 160 };
        AutomationProperties.SetName(date, T("due"));
        var time = new TimePicker { Time = task.Due?.TimeOfDay ?? new TimeSpan(17, 0, 0), MinuteIncrement = 15, ClockIdentifier = Current.Locale.StartsWith("fr", StringComparison.Ordinal) ? "24HourClock" : "12HourClock" };
        AutomationProperties.SetName(time, T("dueTime"));
        void UpdateDue()
        {
            task.Due = date.Date is { } day ? new DateTimeOffset(day.Date.Add(time.Time), DateTimeOffset.Now.Offset) : null;
            board.Save();
        }
        date.DateChanged += (_, _) => UpdateDue();
        time.TimeChanged += (_, _) => UpdateDue();
        dueRow.Children.Add(date);
        dueRow.Children.Add(time);
        SheetBody.Children.Add(Field(T("due"), dueRow));

        var tracking = new Grid { ColumnSpacing = 10 };
        tracking.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        tracking.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var clock = Text(Clock(task.Spent(Now)), tier.Heading + 2, task.RunningSince is null ? "NomiInk2" : "NomiAccent");
        clock.FontFamily = (FontFamily)Application.Current.Resources["NomiMono"];
        tracking.Children.Add(clock);
        liveTimers.Add((clock, null, task.Id));
        var timer = Chip(task.RunningSince is null ? T("startTimer") : T("pauseTimer"), "NomiChip", task.RunningSince is null ? "\uE768" : "\uE769", "SheetTimer");
        timer.Click += (_, _) => { ToggleTimer(task); BuildSheet(task); };
        Grid.SetColumn(timer, 1);
        tracking.Children.Add(timer);
        SheetBody.Children.Add(Field(T("tracked"), tracking));

        var steps = new StackPanel { Spacing = 2 };
        foreach (var step in task.Steps)
        {
            var row = new Grid { ColumnSpacing = 6 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var check = new CheckBox { Content = step.Title, IsChecked = step.Done, MinHeight = 30 };
            check.Click += (_, _) => { step.Done = check.IsChecked == true; board.Save(); };
            row.Children.Add(check);
            if (step.Minutes > 0)
            {
                var minutes = Text($"{step.Minutes} min", tier.Small, "NomiInk3");
                minutes.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(minutes, 1);
                row.Children.Add(minutes);
            }
            var remove = new Button { Content = new FontIcon { Glyph = "\uE711", FontSize = 10 }, Style = (Style)Application.Current.Resources["NomiGhost"], Padding = new Thickness(6) };
            AutomationProperties.SetName(remove, $"{T("delete")} : {step.Title}");
            remove.Click += (_, _) => { task.Steps.Remove(step); board.Save(); BuildSheet(task); };
            Grid.SetColumn(remove, 2);
            row.Children.Add(remove);
            steps.Children.Add(row);
        }
        var addStep = new TextBox { PlaceholderText = T("addStep"), Margin = new Thickness(0, 4, 0, 0) };
        AutomationProperties.SetName(addStep, T("addStep"));
        addStep.KeyDown += (_, args) =>
        {
            if (args.Key != VirtualKey.Enter || addStep.Text.Trim().Length == 0) return;
            args.Handled = true;
            task.Steps.Add(new WorkStep { Title = addStep.Text.Trim() });
            board.Save();
            BuildSheet(task);
        };
        steps.Children.Add(addStep);
        SheetBody.Children.Add(Field(T("steps"), steps));

        var split = new StackPanel { Spacing = 8 };
        if (proposedSteps.Count > 0)
        {
            var proposal = new StackPanel { Spacing = 4, Padding = new Thickness(12, 10, 12, 10) };
            proposal.Children.Add(Eyebrow(T("proposedSteps")));
            foreach (var step in proposedSteps)
                proposal.Children.Add(Text(step.Minutes > 0 ? $"· {step.Title} — {step.Minutes} min" : $"· {step.Title}", tier.Label, "NomiInk2"));
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 6, 0, 0) };
            var keep = Primary(T("addSteps"), "SheetKeepSteps");
            keep.Click += (_, _) =>
            {
                task.Steps.AddRange(proposedSteps);
                var sum = proposedSteps.Sum(step => step.Minutes);
                if (sum > 0) task.Estimate = Math.Max(5, sum);
                proposedSteps = [];
                board.Save();
                BuildSheet(task);
            };
            buttons.Children.Add(keep);
            var drop = Chip(T("dismiss"), "NomiGhost");
            drop.Click += (_, _) => { proposedSteps = []; BuildSheet(task); };
            buttons.Children.Add(drop);
            proposal.Children.Add(buttons);
            split.Children.Add(new Border { Background = Palette("NomiAccentSoft"), CornerRadius = new CornerRadius(Tokens.RadiusControl), Child = proposal });
        }
        else
        {
            var ai = Chip(splitting is null ? T("splitWithNomi") : T("splitting"), "NomiChip", "\uE945", "SheetSplit");
            ai.IsEnabled = splitting is null;
            ai.Click += async (_, _) => await SplitTask(task.Id);
            split.Children.Add(ai);
            if (!inference.Ready && !inference.HasModel) split.Children.Add(Text(T("splitNeedsModel"), tier.Small, "NomiInk3"));
        }
        SheetBody.Children.Add(split);
        SheetBody.Children.Add(DraftSection(task));

        var note = new TextBox { Text = task.Note, PlaceholderText = T("noteHint"), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 72 };
        AutomationProperties.SetName(note, T("note"));
        note.LostFocus += (_, _) => { task.Note = note.Text; board.Save(); };
        SheetBody.Children.Add(Field(T("note"), note));

        var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var delete = Chip(T("delete"), "NomiGhost", "\uE74D", "SheetDelete");
        delete.Click += (_, _) => DeleteTask(task);
        footer.Children.Add(delete);
        SheetBody.Children.Add(footer);
        title.Focus(FocusState.Programmatic);
    }

    private StackPanel Field(string label, UIElement content)
    {
        var field = new StackPanel { Spacing = 6 };
        field.Children.Add(Eyebrow(label));
        field.Children.Add(content);
        return field;
    }

    private async Task SplitTask(string id)
    {
        var task = board.Find(id);
        if (task is null || splitting is not null) return;
        if (!inference.Ready)
        {
            if (!inference.HasModel)
            {
                ShowToast(T("splitNeedsModel"), T("nomiDownload"), () => { CloseSheet(); Show("nomi"); });
                return;
            }
            await PrepareModel();
            if (!inference.Ready) return;
        }
        splitting = new CancellationTokenSource();
        if (sheetTaskId == id) BuildSheet(task);
        try
        {
            var prompt = string.Format(CultureInfo.CurrentCulture, T("splitPrompt"), task.Title, task.Estimate,
                task.Note.Length > 0 ? task.Note : "—");
            var result = await inference.GenerateNomiAsync(prompt, "plan", language, "steps", splitting.Token,
                instruction: $"{T("splitInstruction")} {T(profile.StepSize == "medium" ? "splitMedium" : "splitSmall")} {AdaptiveInstruction()}".Trim());
            proposedSteps = result.Accepted ? TaskBoard.ParseSteps(result.Text) : [];
            if (proposedSteps.Count == 0) ShowToast(T("splitEmpty"), null, null);
        }
        catch (OperationCanceledException)
        {
            proposedSteps = [];
        }
        catch (InferenceException)
        {
            proposedSteps = [];
            ShowToast(T("splitEmpty"), null, null);
        }
        finally
        {
            splitting.Dispose();
            splitting = null;
        }
        if (sheetTaskId == id && board.Find(id) is { } current) BuildSheet(current);
    }

    // Answer to tasks

    private void TaskClicked(object sender, RoutedEventArgs args)
    {
        var draft = CurrentDraft;
        if (draft.Output.Length == 0) return;
        var steps = TaskBoard.ParseSteps(draft.Output);
        var title = draft.Prompt.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? Action.Title;
        var task = board.Add(Short(title, 90), Columns.Todo, contextId, "answer");
        task.Steps = steps;
        var minutes = steps.Sum(step => step.Minutes);
        if (minutes > 0) task.Estimate = Math.Max(5, minutes);
        task.Note = Short(draft.Output, 1200);
        board.Save();
        BuildRail();
        BuildCompanion();
        ShowToast(string.Format(CultureInfo.CurrentCulture, T("answerToTask"), steps.Count), T("open"), () => OpenSheet(task.Id));
    }

    // Toast

    private void ShowToast(string message, string? action, Action? run, string? later = null, Action? runLater = null)
    {
        ToastText.Text = message;
        toastAction = run;
        toastLater = runLater;
        ToastLater.Visibility = later is null ? Visibility.Collapsed : Visibility.Visible;
        ToastLater.Content = later ?? "";
        if (later is not null) AutomationProperties.SetName(ToastLater, later);
        ToastAction.Visibility = action is null ? Visibility.Collapsed : Visibility.Visible;
        ToastAction.Content = action ?? "";
        if (action is not null) AutomationProperties.SetName(ToastAction, action);
        Toast.Visibility = Visibility.Visible;
        Announce(ToastText, message);
        if (motion) Reveal(Toast, 16);
        toastTimer ??= DispatcherQueue.CreateTimer();
        toastTimer.Stop();
        toastTimer.Interval = TimeSpan.FromSeconds(action is null ? 3.5 : 6);
        toastTimer.Tick += HideToast;
        toastTimer.Start();
    }

    private void HideToast(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        sender.Tick -= HideToast;
        sender.Stop();
        Toast.Visibility = Visibility.Collapsed;
        toastAction = null;
        toastLater = null;
    }

    private void ToastActionClicked(object sender, RoutedEventArgs args)
    {
        var run = toastAction;
        Toast.Visibility = Visibility.Collapsed;
        toastAction = null;
        run?.Invoke();
    }
}
