using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;

namespace Nomi;

public sealed partial class MainWindow
{
    private static readonly HttpClient nomiWeb = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly RoutineStore routines = new();
    private readonly string agendaCache = Path.Combine(SecureFile.Folder, "agenda.ics");
    private PhraseResult? routineDraft;
    private string routinePhrase = "";
    private Routine? readyRoutine;
    private DateTime readyDate;
    private double lastIdle;
    private DateTimeOffset? agendaFetched;
    private IReadOnlyList<Meeting> todayMeetings = [];
    private DateTime meetingsDate;
    private string agendaStatus = "";
    private bool agendaBusy;
    private string updateStatus = "";
    private Release? latest;
    private IReadOnlyList<RescueLine>? rescue;

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput
    {
        public uint Size;
        public uint Time;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInput info);

    private static double IdleMinutes()
    {
        var info = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        return GetLastInputInfo(ref info) ? unchecked((uint)Environment.TickCount - info.Time) / 60000.0 : 0;
    }

    private string TriggerName(string trigger) => T($"trigger-{trigger}");

    private string DaysText(IReadOnlyCollection<DayOfWeek> days)
    {
        if (days.Count == 7) return T("routineEveryDay");
        if (days.Count == 5 && Routine.WorkingDays.All(days.Contains)) return T("routineWeekdays");
        var names = CultureInfo.GetCultureInfo(Current.Locale).DateTimeFormat;
        return string.Join(", ", days.OrderBy(day => ((int)day + 6) % 7).Select(day => names.GetDayName(day)));
    }

    private string RoutineSentence(Routine routine) =>
        $"{TriggerName(routine.Trigger)} · {DaysText(routine.Days)} · {Minutes(routine.Minutes)}";

    private IReadOnlyList<Meeting> Meetings(DateTimeOffset now)
    {
        if (meetingsDate == now.Date) return todayMeetings;
        meetingsDate = now.Date;
        todayMeetings = profile.AgendaSource is not null && SecureFile.Read(agendaCache) is { } ics ? Agenda.On(ics, now.Date) : [];
        return todayMeetings;
    }

    private void CheckRoutines(string? happened = null)
    {
        var now = Now;
        if (readyRoutine is { } shown && (!routines.Items.Contains(shown) || shown.LastRun?.Date == now.Date || readyDate != now.Date)) readyRoutine = null;
        var idle = IdleMinutes();
        var back = lastIdle >= 10 && idle < 1;
        if (happened is null) lastIdle = idle;
        if (readyRoutine is not null) return;
        var moment = new RoutineMoment(now, profile.Day, happened, happened is null ? idle : 0, back, Agenda.FirstMeetingEnd(Meetings(now), profile.Day));
        if (routines.Ready(moment).FirstOrDefault() is not { } due) return;
        readyRoutine = due;
        readyDate = now.Date;
        NotifyAway("Nomi", T("routineReady"), "routines");
        if (happened is not null) return;
        if (!Busy) ShowToast(string.Format(CultureInfo.CurrentCulture, T("routineReadyToast"), due.Name), T("routineSee"), () => Show("routines"));
        if (view == "routines") Refresh();
        else { BuildRail(); BuildCompanion(); }
    }

    private StackPanel RoutineReadyContent(Routine routine)
    {
        var stack = new StackPanel { Spacing = 8 };
        var name = Text(routine.Name, tier.Body);
        name.FontWeight = FontWeights.SemiBold;
        stack.Children.Add(name);
        stack.Children.Add(Text(RoutineSentence(routine), tier.Small, "NomiInk3"));
        foreach (var step in routine.Steps.Take(4)) stack.Children.Add(Text($"• {step.Title} — {Minutes(step.Minutes)}", tier.Label, "NomiInk2"));
        if (routine.Document is { } document) stack.Children.Add(Text(string.Format(CultureInfo.CurrentCulture, T("routineDocumentReady"), Path.GetFileName(document)), tier.Small, "NomiInk3"));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var start = Primary(T("routineStart"), "RoutineStart");
        start.Click += async (_, _) => await StartRoutine(routine);
        var later = Chip(T("routineLater"), "NomiChip", null, "RoutineLater");
        later.Click += (_, _) => { routines.Snooze(routine, Now); readyRoutine = null; Refresh(); };
        var skip = Chip(T("routineSkip"), "NomiGhost", null, "RoutineSkip");
        skip.Click += (_, _) => { routines.Ran(routine, Now); readyRoutine = null; Refresh(); };
        buttons.Children.Add(start);
        buttons.Children.Add(later);
        buttons.Children.Add(skip);
        stack.Children.Add(buttons);
        stack.Children.Add(Text(T("routineReadyNote"), tier.Small, "NomiInk3"));
        return stack;
    }

    private async Task StartRoutine(Routine routine)
    {
        var now = Now;
        var task = board.Add(routine.Name, Columns.Todo, null, "routine");
        task.Steps = routine.Steps.Select(step => new WorkStep { Title = step.Title, Minutes = step.Minutes }).ToList();
        task.Estimate = routine.Minutes;
        board.Start(task, now);
        routines.Ran(routine, now);
        if (readyRoutine == routine) readyRoutine = null;
        Refresh();
        ShowToast(string.Format(CultureInfo.CurrentCulture, T("routineStarted"), routine.Name), T("open"), () => OpenSheet(task.Id));
        if (routine.Document is not { } document) return;
        try
        {
            if (AgendaSource.Remote(document) is { } uri) await Launcher.LaunchUriAsync(uri);
            else if (File.Exists(document)) await Launcher.LaunchFileAsync(await StorageFile.GetFileFromPathAsync(document));
            else ShowToast(T("routineDocumentMissing"), null, null);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or COMException)
        {
            ShowToast(T("routineDocumentMissing"), null, null);
        }
    }

    private bool routinePhraseSeeded;
    private int routineExample;

    private string[] RoutineExamples() => T("routineExamples").Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private void BuildRoutines()
    {
        RoutinesBody.Children.Clear();
        if (!routinePhraseSeeded)
        {
            routinePhraseSeeded = true;
            if (routinePhrase.Length == 0 && RoutineExamples() is [var first, ..]) routinePhrase = first;
        }
        var titles = new StackPanel { Spacing = 6 };
        titles.Children.Add(Heading(T("routines")));
        var intro = Text(T("routinesIntro"), tier.Body, "NomiInk2");
        intro.TextWrapping = TextWrapping.WrapWholeWords;
        intro.MaxWidth = tier.Body * 48;
        intro.HorizontalAlignment = HorizontalAlignment.Left;
        titles.Children.Add(intro);
        titles.Margin = new Thickness(0, 0, 0, 6);
        RoutinesBody.Children.Add(titles);
        RoutinesBody.Children.Add(RoutineComposer());

        if (routineDraft is null && RoutineStore.Suggest(board.Tasks, routines.Items, Now) is { } suggested
            && !board.Dismissed.Contains($"routine:{RoutineStore.Key(suggested.Name)}"))
        {
            var idea = new StackPanel { Spacing = 8 };
            idea.Children.Add(Eyebrow(T("routineSuggestTitle")));
            idea.Children.Add(Text(string.Format(CultureInfo.CurrentCulture, T("routineSuggestBody"), suggested.Name, DaysText(suggested.Days)), tier.Label));
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var create = Chip(T("routineSuggestCreate"), "NomiChip", null, "RoutineSuggest");
            create.Click += (_, _) => { routineDraft = new(suggested, true, true); routinePhrase = ""; Refresh(); };
            var no = Chip(T("routineSuggestDismiss"), "NomiGhost", null, "RoutineSuggestDismiss");
            no.Click += (_, _) => { board.Dismissed.Add($"routine:{RoutineStore.Key(suggested.Name)}"); SaveProfile(); board.Save(); Refresh(); };
            buttons.Children.Add(create);
            buttons.Children.Add(no);
            idea.Children.Add(buttons);
            var card = Glass(idea, 18);
            Mark(card, "RoutineSuggestion", T("routineSuggestTitle"));
            RoutinesBody.Children.Add(card);
        }

        var list = new StackPanel { Spacing = 10 };
        AutomationProperties.SetName(list, T("routinesSaved"));
        if (routines.Items.Count == 0)
        {
            var note = Text(T("routinesEmpty"), tier.Label, "NomiInk2");
            note.TextWrapping = TextWrapping.WrapWholeWords;
            var empty = new Border { Background = Palette("NomiSurface"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 14, 16, 14), Child = note };
            Mark(empty, "RoutinesEmpty", T("routinesEmpty"));
            list.Children.Add(empty);
        }
        foreach (var routine in routines.Items.OrderBy(item => Array.IndexOf(Triggers.All, item.Trigger)).ThenBy(item => item.Created))
            list.Children.Add(RoutineCard(routine));
        RoutinesBody.Children.Add(list);
    }

    private UIElement RoutineComposer()
    {
        var stack = new StackPanel();
        stack.Children.Add(Brow(T("routineNew"), "NomiAccent"));
        var size = tier.Heading * 1.05;
        var clear = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var box = new TextBox
        {
            Text = routinePhrase, PlaceholderText = T("routinePhraseHint"), TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, IsSpellCheckEnabled = false,
            FontSize = size, FontWeight = FontWeights.Medium, Padding = new Thickness(0), MinHeight = 0, Height = Math.Ceiling(size * 1.35 * 2 + 4),
            BorderThickness = new Thickness(0), Background = clear, Margin = new Thickness(0, 5, 0, 6)
        };
        foreach (var state in new[] { "", "PointerOver", "Focused", "Disabled" })
        {
            box.Resources[$"TextControlBackground{state}"] = clear;
            box.Resources[$"TextControlBorderBrush{state}"] = clear;
        }
        box.Resources["TextControlForegroundFocused"] = Palette("NomiInk");
        box.Resources["TextControlForegroundPointerOver"] = Palette("NomiInk");
        AutomationProperties.SetName(box, T("routineNew"));
        AutomationProperties.SetHelpText(box, T("routinePhraseExamples"));
        AutomationProperties.SetAutomationId(box, "RoutinePhrase");
        stack.Children.Add(box);
        var chips = new WrapPanel { Spacing = 6, Margin = new Thickness(0, 6, 0, 16), MinHeight = 28 };
        var chipsHost = new Border { Child = chips };
        Mark(chipsHost, "RoutineChips", T("routineUnderstood"));
        AutomationProperties.SetLiveSetting(chipsHost.Child, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        void Chips()
        {
            chips.Children.Clear();
            var text = box.Text.Trim();
            if (text.Length == 0) return;
            var parsed = RoutinePhrase.Parse(text, language);
            if (parsed.HasTrigger) chips.Children.Add(RoutineChip(T("routineWhen"), TriggerName(parsed.Routine.Trigger), true));
            if (parsed.Understood) chips.Children.Add(RoutineChip(T("routineDays"), DaysText(parsed.Routine.Days), true));
            for (var index = 0; index < parsed.Routine.Steps.Count; index++)
                chips.Children.Add(RoutineChip($"{index + 1} ·", parsed.Routine.Steps[index].Title, false));
            if (parsed.Understood) return;
            var hint = Text(T(parsed.HasTrigger ? "routineNeedAction" : "routinePhraseExamples"), 12, "NomiInk3");
            hint.TextWrapping = TextWrapping.WrapWholeWords;
            hint.VerticalAlignment = VerticalAlignment.Center;
            chips.Children.Add(hint);
        }
        Chips();
        box.TextChanged += (_, _) => { routinePhrase = box.Text; Chips(); };
        stack.Children.Add(chipsHost);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var create = Primary(T("routineCreate"), "RoutineCreate");
        void Create()
        {
            var text = box.Text.Trim();
            if (text.Length == 0) return;
            routinePhrase = text;
            var parsed = RoutinePhrase.Parse(text, language);
            if (parsed.Understood) SaveRoutine(parsed.Routine);
            else { routineDraft = parsed; Refresh(); }
        }
        create.Click += (_, _) => Create();
        box.PreviewKeyDown += (_, args) =>
        {
            if (args.Key != VirtualKey.Enter || Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down)) return;
            args.Handled = true;
            Create();
        };
        var example = Chip(T("routineExample"), "NomiGhost", null, "RoutineExample");
        example.Click += (_, _) =>
        {
            var examples = RoutineExamples();
            if (examples.Length == 0) return;
            routineExample = (routineExample + 1) % examples.Length;
            box.Text = examples[routineExample];
        };
        actions.Children.Add(create);
        actions.Children.Add(example);
        HeroButtons(actions);
        stack.Children.Add(actions);
        if (routineDraft is { } draft)
        {
            var preview = RoutinePreview(draft);
            preview.Margin = new Thickness(0, 16, 0, 0);
            stack.Children.Add(preview);
        }
        return LitCard(stack, "RoutineComposer", T("routineNew"), new Thickness(24, 22, 24, 22));
    }

    private Border RoutineChip(string label, string value, bool when)
    {
        var text = new TextBlock { FontSize = 12, Foreground = Palette("NomiInk"), VerticalAlignment = VerticalAlignment.Center };
        text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = label + "\u2002", Foreground = Palette("NomiInk3") });
        text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = value, FontWeight = FontWeights.SemiBold });
        var chip = new Border
        {
            Child = text, Padding = new Thickness(10, 4, 10, 4), BorderThickness = new Thickness(1),
            Background = Palette(when ? "NomiAccentSoft" : "NomiSurface2"),
            BorderBrush = when ? new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent) : Palette("NomiLine")
        };
        Capsule(chip);
        return chip;
    }

    private void SaveRoutine(Routine routine)
    {
        var index = routines.Items.FindIndex(item => item.Id == routine.Id);
        var added = index < 0;
        if (added) routines.Items.Add(routine);
        else routines.Items[index] = routine;
        routines.Save();
        routineDraft = null;
        routinePhrase = "";
        Refresh();
        ShowToast(string.Format(CultureInfo.CurrentCulture, T("routineSaved"), routine.Name), added ? T("undo") : null, added ? () =>
        {
            routines.Items.Remove(routine);
            routines.Save();
            Refresh();
        } : null);
    }

    private Border RoutinePreview(PhraseResult draft)
    {
        var routine = draft.Routine;
        var stack = new StackPanel { Spacing = 10, Padding = new Thickness(14, 12, 14, 12) };
        var title = Text(T(draft.Understood ? "routineUnderstood" : "routineNotUnderstood"), tier.Body);
        title.FontWeight = FontWeights.SemiBold;
        stack.Children.Add(title);
        if (!draft.Understood) stack.Children.Add(Text(T(draft.HasName ? "routineNeedMoment" : "routineNeedAction"), tier.Label, "NomiInk2"));
        var trigger = new ComboBox
        {
            ItemsSource = Triggers.All.Select(TriggerName).ToArray(),
            SelectedIndex = draft.HasTrigger ? Array.IndexOf(Triggers.All, routine.Trigger) : -1,
            PlaceholderText = T("routineTrigger"),
            MinWidth = 260
        };
        AutomationProperties.SetName(trigger, T("routineTrigger"));
        AutomationProperties.SetAutomationId(trigger, "RoutineTrigger");
        trigger.SelectionChanged += (_, _) =>
        {
            if (updating || trigger.SelectedIndex < 0) return;
            routine.Trigger = Triggers.All[trigger.SelectedIndex];
            routineDraft = draft with { HasTrigger = true };
            Refresh();
        };
        stack.Children.Add(Field(T("routineTrigger"), trigger));
        var names = CultureInfo.GetCultureInfo(Current.Locale).DateTimeFormat;
        var days = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var day in Routine.WorkingDays.Append(DayOfWeek.Saturday).Append(DayOfWeek.Sunday))
        {
            var toggle = new ToggleButton { Content = names.GetAbbreviatedDayName(day), IsChecked = routine.Days.Contains(day), MinWidth = 46, Padding = new Thickness(8, 4, 8, 4) };
            AutomationProperties.SetName(toggle, names.GetDayName(day));
            AutomationProperties.SetAutomationId(toggle, $"RoutineDay_{(int)day}");
            toggle.Click += (_, _) =>
            {
                if (toggle.IsChecked == true) { if (!routine.Days.Contains(day)) routine.Days.Add(day); }
                else if (routine.Days.Count > 1) routine.Days.Remove(day);
                else toggle.IsChecked = true;
            };
            days.Children.Add(toggle);
        }
        stack.Children.Add(Field(T("routineDays"), days));
        if (routine.Steps.Count > 0)
        {
            var steps = new StackPanel { Spacing = 3 };
            for (var index = 0; index < routine.Steps.Count; index++)
                steps.Children.Add(Text($"{index + 1}. {routine.Steps[index].Title} — {Minutes(routine.Steps[index].Minutes)}", tier.Label, "NomiInk2"));
            stack.Children.Add(Field(T("routineSteps"), steps));
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var save = Primary(T("routineSave"), "RoutineSave");
        save.IsEnabled = draft.HasName && (draft.HasTrigger || trigger.SelectedIndex >= 0);
        save.Click += (_, _) => SaveRoutine(routine);
        var discard = Chip(T("routineDiscard"), "NomiGhost", null, "RoutineDiscard");
        discard.Click += (_, _) => { routineDraft = null; Refresh(); };
        buttons.Children.Add(save);
        buttons.Children.Add(discard);
        stack.Children.Add(buttons);
        var card = new Border { Background = Palette("NomiSurface2"), CornerRadius = new CornerRadius(Tokens.RadiusControl), Child = stack };
        Mark(card, "RoutinePreview", T(draft.Understood ? "routineUnderstood" : "routineNotUnderstood"));
        return card;
    }

    private static Routine Clone(Routine routine) =>
        System.Text.Json.JsonSerializer.Deserialize<Routine>(System.Text.Json.JsonSerializer.Serialize(routine))!;

    private Border RoutineCard(Routine routine)
    {
        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Opacity = routine.Enabled ? 1 : 0.6 };
        var name = Text(routine.Name, tier.Body);
        name.FontWeight = FontWeights.SemiBold;
        name.Margin = new Thickness(0, 0, 0, 3);
        titles.Children.Add(name);
        var parts = new List<string> { TriggerName(routine.Trigger), DaysText(routine.Days) };
        if (routine.Steps.Count > 0) parts.Add(string.Join(", ", routine.Steps.Take(6).Select(step => step.Title)));
        if (routine.Document is { } document) parts.Add(Path.GetFileName(document));
        var detail = Text(string.Join(" · ", parts), tier.Label, "NomiInk3");
        detail.TextWrapping = TextWrapping.WrapWholeWords;
        titles.Children.Add(detail);
        grid.Children.Add(titles);
        var more = new Button
        {
            Content = new FontIcon { Glyph = "\uE712", FontSize = 14 }, Style = (Style)Application.Current.Resources["NomiGhost"],
            Padding = new Thickness(8), MinHeight = 0, VerticalAlignment = VerticalAlignment.Center, Flyout = RoutineMenu(routine)
        };
        AutomationProperties.SetName(more, string.Format(CultureInfo.CurrentCulture, T("routineMore"), routine.Name));
        AutomationProperties.SetAutomationId(more, "RoutineMore");
        ToolTipService.SetToolTip(more, routine.LastRun is { } last
            ? string.Format(CultureInfo.CurrentCulture, T("routineLast"), last.Date == Now.Date ? At(last) : Languages.Get(language).Day(last))
            : T("routineNever"));
        Grid.SetColumn(more, 1);
        grid.Children.Add(more);
        var toggle = new ToggleSwitch { IsOn = routine.Enabled, OnContent = null, OffContent = null, MinWidth = 0, Margin = new Thickness(0, 0, -10, 0), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(toggle, string.Format(CultureInfo.CurrentCulture, T("routineEnabled"), routine.Name));
        AutomationProperties.SetAutomationId(toggle, "RoutineEnabled");
        foreach (var state in new[] { "", "PointerOver", "Pressed" })
        {
            toggle.Resources[$"ToggleSwitchFillOn{state}"] = Palette("NomiAccent");
            toggle.Resources[$"ToggleSwitchStrokeOn{state}"] = Palette("NomiAccent");
        }
        toggle.Toggled += (_, _) =>
        {
            if (updating) return;
            routine.Enabled = toggle.IsOn;
            titles.Opacity = toggle.IsOn ? 1 : 0.6;
            routines.Save();
        };
        Grid.SetColumn(toggle, 2);
        grid.Children.Add(toggle);
        var card = new Border
        {
            Background = Palette("NomiSurface"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16, 14, 16, 14), Child = grid, ContextFlyout = RoutineMenu(routine)
        };
        Mark(card, "RoutineCard", routine.Name);
        return card;
    }

    private MenuFlyout RoutineMenu(Routine routine)
    {
        var menu = new MenuFlyout();
        void Item(string text, string glyph, string id, Action act)
        {
            var item = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
            AutomationProperties.SetAutomationId(item, id);
            item.Click += (_, _) => act();
            menu.Items.Add(item);
        }
        Item(T("routineRun"), "\uE768", "RoutineRun", () => _ = StartRoutine(routine));
        Item(T("routineEdit"), "\uE70F", "RoutineEdit", () => { routineDraft = new(Clone(routine), true, true); routinePhrase = ""; Refresh(); RoutinesPanel.ChangeView(null, 0, null); });
        Item(routine.Document is null ? T("routineDocument") : T("routineDocumentRemove"), "\uE8A5", "RoutineDocument", () =>
        {
            if (routine.Document is not null) { routine.Document = null; routines.Save(); Refresh(); return; }
            _ = PickRoutineDocument(routine);
        });
        Item(T("routineDelete"), "\uE74D", "RoutineDelete", () =>
        {
                var index = routines.Items.IndexOf(routine);
                routines.Items.Remove(routine);
                routines.Save();
                if (readyRoutine == routine) readyRoutine = null;
                Refresh();
                ShowToast(string.Format(CultureInfo.CurrentCulture, T("routineDeleted"), routine.Name), T("undo"), () =>
                {
                    routines.Items.Insert(Math.Clamp(index, 0, routines.Items.Count), routine);
                    routines.Save();
                    Refresh();
                });
        });
        return menu;
    }

    private async Task PickRoutineDocument(Routine routine)
    {
        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            var file = await picker.PickSingleFileAsync();
            if (file is null) return;
            routine.Document = file.Path;
            routines.Save();
            Refresh();
        }
        catch (COMException)
        {
            ShowToast(T("routineDocumentMissing"), null, null);
        }
    }
}
