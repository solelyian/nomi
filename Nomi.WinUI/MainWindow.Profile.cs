using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Storage.Pickers;
using Windows.System;

namespace Nomi;

public sealed partial class MainWindow
{
    private const string FeedbackUrl = "https://github.com/solelyian/nomi/issues/new";
    private const string ReleasesUrl = "https://github.com/solelyian/nomi/releases/latest";

    private static readonly string[] SuggestionKinds = ["overrun", "due", "late", "pace", "overload", "split"];

    private const string Atkinson = "ms-appx:///Assets/Fonts/AtkinsonHyperlegibleNext.ttf#Atkinson Hyperlegible Next";

    private FontFamily readingFont = new(Atkinson);
    private string readingLanguage = "";

    private void ApplyReading()
    {
        var current = Languages.Get(language);
        if (readingLanguage == current.Code) return;
        readingLanguage = current.Code;
        var fallback = current.Font.Length > 0 ? $", {current.Font}" : "";
        readingFont = new FontFamily(Atkinson + fallback);
        Application.Current.Resources["ContentControlThemeFontFamily"] = readingFont;
        Application.Current.Resources["NomiDisplay"] = new FontFamily(Atkinson + fallback);
    }

    private string NumberModeName(string mode) => T(mode switch
    {
        NumberModes.Proportions => "numbersProportions",
        NumberModes.Figures => "numbersFigures",
        _ => "numbersWords"
    });

    private void SettingsSection(string title, string? help = null)
    {
        var heading = Text(title, tier.Heading);
        heading.FontWeight = FontWeights.SemiBold;
        heading.Margin = new Thickness(0, settingsContent.Children.Count == 0 ? 0 : tier.Gap * 1.5, 0, help is null ? 10 : 4);
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
        settingsContent.Children.Add(heading);
        if (help is not null)
        {
            var note = Text(help, tier.Label, "NomiInk2");
            note.TextWrapping = TextWrapping.WrapWholeWords;
            note.Margin = new Thickness(0, 0, 0, 10);
            settingsContent.Children.Add(note);
        }
        settingsRows = new StackPanel();
        settingsContent.Children.Add(new Border
        {
            Background = Palette("NomiSurface"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Child = settingsRows
        });
        var link = new Button
        {
            Content = title, Style = (Style)Application.Current.Resources["NomiGhost"], HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 8, 10, 8), FontSize = tier.Label,
            Foreground = Palette("NomiInk3"), MinHeight = 0
        };
        link.Click += (_, _) => heading.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0, AnimationDesired = motion });
        settingsNav.Children.Add(link);
    }

    private void ChangeProfile(Action change)
    {
        change();
        if (Root.ActualWidth > 0) tier = Scaled(Tokens.For(Root.ActualWidth));
        SaveProfile();
        ApplyReading();
        ApplyPresence();
        Refresh();
    }

    private void BuildAdaptationSettings()
    {
        SettingsSection(T("numbersSection"), T("numbersSectionHelp"));
        var modes = NumberModes.All;
        AddSetting(T("numbers"), T("numbersHelp"), [.. modes.Select(NumberModeName)], Array.IndexOf(modes, profile.Numbers),
            value => ChangeProfile(() => profile.Numbers = modes[value]));
        SettingsAdd(Text(string.Format(CultureInfo.CurrentCulture, T("numbersExample"),
            Readable.Clock(profile.Day.At(Now, profile.Day.LunchEnd).AddMinutes(20), profile.Day.At(Now, profile.Day.LunchStart), profile.Numbers, language, profile.Day),
            Readable.Duration(40, profile.Numbers, language)), tier.Small, "NomiInk3"));

        SettingsSection(T("daySection"), T("daySectionHelp"));
        AddTime(T("dayStart"), profile.DayStart, value => profile.DayStart = value);
        AddTime(T("lunchStart"), profile.LunchStart, value => profile.LunchStart = value);
        AddTime(T("lunchEnd"), profile.LunchEnd, value => profile.LunchEnd = value);
        AddTime(T("dayEnd"), profile.DayEnd, value => profile.DayEnd = value);
        AddSetting(T("stepSize"), T("stepSizeHelp"), [T("stepSmall"), T("stepMedium")], profile.StepSize == "medium" ? 1 : 0,
            value => ChangeProfile(() => profile.StepSize = value == 1 ? "medium" : "small"));
        AddSwitch(T("calm"), T("calmHelp"), profile.Calm,
            value => ChangeProfile(() => profile.Calm = value));
        AddSwitch(T("chain"), T("chainHelp"), profile.Chain,
            value => ChangeProfile(() => profile.Chain = value));

        BuildAgendaSettings();
        BuildPresence();
        BuildMemory();
        BuildData();
    }

    private void AddTextSize()
    {
        var scale = new Slider
        {
            Minimum = 90, Maximum = 130, StepFrequency = 5, SmallChange = 5, LargeChange = 10, Value = profile.TextScale,
            Width = 160, VerticalAlignment = VerticalAlignment.Center
        };
        foreach (var state in new[] { "", "PointerOver", "Pressed" })
        {
            scale.Resources[$"SliderTrackValueFill{state}"] = Palette("NomiAccent");
            scale.Resources[$"SliderThumbBackground{state}"] = Palette("NomiAccent");
        }
        AutomationProperties.SetName(scale, T("textSize"));
        AutomationProperties.SetHelpText(scale, T("textSizeHelp"));
        AutomationProperties.SetAutomationId(scale, "SettingsTextSize");
        var shown = Text($"{profile.TextScale} %", tier.Label, "NomiInk2");
        shown.FontFamily = (FontFamily)Application.Current.Resources["NomiMono"];
        shown.MinWidth = 44;
        shown.VerticalAlignment = VerticalAlignment.Center;
        var pair = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        pair.Children.Add(scale);
        pair.Children.Add(shown);
        var apply = DispatcherQueue.CreateTimer();
        apply.Interval = TimeSpan.FromMilliseconds(450);
        apply.IsRepeating = false;
        apply.Tick += (_, _) =>
        {
            if ((int)scale.Value == profile.TextScale) return;
            ChangeProfile(() => profile.TextScale = (int)scale.Value);
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (FindById(SettingsBody, "SettingsTextSize") is Control control) control.Focus(FocusState.Programmatic);
            });
        };
        scale.ValueChanged += (_, args) =>
        {
            if (updating) return;
            shown.Text = $"{(int)args.NewValue} %";
            apply.Stop();
            apply.Start();
        };
        SettingsAdd(SettingRow(T("textSize"), T("textSizeHelp"), pair));
    }

    private Windows.Media.Playback.MediaPlayer? chimePlayer;

    private void Chime(string kind)
    {
        if (!profile.Sounds) return;
        var file = kind switch { "done" => "Windows Proximity Notification.wav", "end" => "Speech Off.wav", _ => "Windows Notify System Generic.wav" };
        var path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", file);
        if (!System.IO.File.Exists(path)) return;
        try
        {
            chimePlayer ??= new Windows.Media.Playback.MediaPlayer { Volume = 0.4 };
            chimePlayer.Source = Windows.Media.Core.MediaSource.CreateFromUri(new Uri(path));
            chimePlayer.Play();
        }
        catch (Exception) { }
    }

    private void BuildReadingSettings()
    {
        SettingsSection(T("settingsAccessibility"));
        AddSwitch(T("reducedMotion"), T("motionHelp"), profile.Motion == "reduced",
            on => ChangeProfile(() => profile.Motion = on ? "reduced" : "system"));
        AddSwitch(T("strongContrast"), T("contrastHelp"), profile.Contrast == "strong",
            on => ChangeProfile(() => profile.Contrast = on ? "strong" : "standard"));
        AddTextSize();
        AddSwitch(T("sounds"), T("soundsHelp"), profile.Sounds, on => ChangeProfile(() => profile.Sounds = on), "SettingsSounds");
        BuildModelSettings();
    }

    private void BuildModelSettings()
    {
        SettingsSection(T("settingsModels"));
        var items = ResourceItems();
        foreach (var item in items)
        {
            var where = item.Present ? T("resOnComputer")
                : item.Busy ? T("resGetting")
                : string.Format(CultureInfo.CurrentCulture, T("resToGet"), Gigabytes(item.Bytes));
            var state = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            state.Children.Add(new Ellipse
            {
                Width = 7, Height = 7, VerticalAlignment = VerticalAlignment.Center,
                Fill = Palette(item.Present ? "NomiOk" : item.Busy ? "NomiAccent" : "NomiLineStrong")
            });
            AutomationProperties.SetAutomationId(state, $"SettingsResource_{item.Id}");
            AutomationProperties.SetName(state, $"{item.Name} : {where}");
            var role = T(item.Id switch { "vision" => "resVisionName", "speech" => "resSpeechName", _ => "resReasoningName" });
            SettingsAdd(SettingRow($"{item.Name.Split(" · ")[0]} · {role}", where, state));
        }
        if (items.All(item => item.Present) || ResourcesState(items) == LocalResources.Busy) return;
        var download = Chip(ResourcesAction(items), "NomiChip", "\uE896", "SettingsDownload");
        download.HorizontalAlignment = HorizontalAlignment.Left;
        download.Click += (_, _) => _ = PrepareResources();
        SettingsAdd(SettingRow(T("oobe-modelTitle"), ResourcesStatus(items), download));
    }

    private void BuildPresence()
    {
        SettingsSection(T("presenceSection"), T("presenceSectionHelp"));
        AddSwitch(T("keepRunning"), T("keepRunningHelp"), profile.KeepRunning,
            value => ChangeProfile(() => profile.KeepRunning = value));
        AddSwitch(T("startWithWindows"), T("startWithWindowsHelp"), AutoStart.Enabled,
            value => { AutoStart.Set(value); Refresh(); });
        AddSwitch(T("captureShortcut"), T("captureShortcutHelp"), profile.CaptureHotKey,
            value => ChangeProfile(() => profile.CaptureHotKey = value));
        if (hotKeyTaken) SettingsAdd(Text(T("captureShortcutTaken"), tier.Small, "NomiAccent"));
        AddSwitch(T("dueReminders"), T("dueRemindersHelp"), profile.DueReminders,
            value => ChangeProfile(() => profile.DueReminders = value));
        if (profile.DueReminders)
            AddSetting(T("reminderLead"), T("reminderLeadHelp"), [T("reminderLeadStart"), T("reminderLeadQuarter"), T("reminderLeadHour")],
                Math.Max(0, Array.IndexOf(ReminderLeads.All, profile.ReminderLead)), value => ChangeProfile(() => profile.ReminderLead = ReminderLeads.All[value]));
        if (!profile.KeepRunning) return;
        AddSwitch(T("notifications"), T("notificationsHelp"), profile.Notifications,
            value => ChangeProfile(() => profile.Notifications = value));
    }

    private void AddTime(string label, TimeSpan value, Action<TimeSpan> changed)
    {
        var card = new Border();
        var grid = new Grid { ColumnSpacing = 16 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = Text(label, tier.Body);
        title.FontWeight = FontWeights.SemiBold;
        title.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(title);
        var picker = new TimePicker { ClockIdentifier = "24HourClock", MinuteIncrement = 15, SelectedTime = value, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(picker, label);
        picker.SelectedTimeChanged += (_, args) =>
        {
            if (updating || args.NewTime is not { } time || time == value) return;
            var before = (profile.DayStart, profile.LunchStart, profile.LunchEnd, profile.DayEnd);
            changed(time);
            if (!new Day(profile.DayStart, profile.LunchStart, profile.LunchEnd, profile.DayEnd).Valid)
            {
                (profile.DayStart, profile.LunchStart, profile.LunchEnd, profile.DayEnd) = before;
                ShowToast(T("dayInvalid"), null, null);
                Refresh();
                return;
            }
            ChangeProfile(() => { });
        };
        Grid.SetColumn(picker, 1);
        grid.Children.Add(picker);
        card.Child = grid;
        SettingsAdd(card);
    }

    private static string Hm(TimeSpan time) => time.ToString(@"hh\:mm", CultureInfo.InvariantCulture);

    private static string KindKey(string kind) => kind switch
    {
        "overrun" => "kindOverrun",
        "due" => "kindDue",
        "late" => "kindLate",
        "pace" => "kindPace",
        "overload" => "kindOverload",
        _ => "kindSplit"
    };

    private Grid MemoryLine(string label, string value, Button? action = null)
    {
        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(Text(label, tier.Small, "NomiInk3"));
        text.Children.Add(Text(value, tier.Body));
        grid.Children.Add(text);
        if (action is not null)
        {
            action.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(action, 1);
            grid.Children.Add(action);
        }
        return grid;
    }

    private void BuildMemory()
    {
        SettingsSection(T("memorySection"), T("memoryHelp"));
        var stack = new StackPanel { Spacing = 12 };
        var (ratio, samples) = board.Pace();
        stack.Children.Add(MemoryLine(T("memoryNumbers"), NumberModeName(profile.Numbers)));
        stack.Children.Add(MemoryLine(T("memoryPace"), samples >= 3 ? Readable.Pace(ratio, language)
            : string.Format(CultureInfo.CurrentCulture, T("metricLearning"), samples, 3)));
        stack.Children.Add(MemoryLine(T("memoryDay"), string.Format(CultureInfo.CurrentCulture, T("memoryDayValue"),
            Hm(profile.DayStart), Hm(profile.LunchStart), Hm(profile.LunchEnd), Hm(profile.DayEnd))));
        stack.Children.Add(MemoryLine(T("memorySteps"), T(profile.StepSize == "medium" ? "stepMedium" : "stepSmall")));
        stack.Children.Add(MemoryLine(T("memoryCalm"), T(profile.Calm ? "memoryCalmOn" : "memoryCalmOff")));
        foreach (var kind in SuggestionKinds)
        {
            var muted = profile.Muted.Contains(kind);
            if (!muted && !profile.Signals.ContainsKey(kind)) continue;
            var signal = profile.Signals.GetValueOrDefault(kind) ?? new Signal();
            var value = string.Format(CultureInfo.CurrentCulture, T("memorySignal"), signal.Accepted, signal.Dismissed)
                + (muted ? $" · {T("memoryMuted")}" : "");
            Button? resume = null;
            if (muted)
            {
                resume = Chip(T("memoryResume"), "NomiGhost", null, $"Resume_{kind}");
                AutomationProperties.SetName(resume, $"{T("memoryResume")} : {T(KindKey(kind))}");
                resume.Click += (_, _) => ChangeProfile(() => profile.Resume(kind));
            }
            stack.Children.Add(MemoryLine(T(KindKey(kind)), value, resume));
        }
        stack.Children.Add(Text(T("memoryCorrections"), tier.Small, "NomiInk3"));
        if (profile.Corrections.Count == 0) stack.Children.Add(Text(T("memoryNoCorrections"), tier.Label, "NomiInk2"));
        foreach (var correction in profile.Corrections.ToArray())
        {
            var remove = Chip(T("remove"), "NomiGhost");
            AutomationProperties.SetName(remove, $"{T("remove")} : {correction}");
            remove.Click += (_, _) => ChangeProfile(() => profile.Corrections.Remove(correction));
            stack.Children.Add(MemoryLine("", correction, remove));
        }
        var add = new Grid { ColumnSpacing = 8 };
        add.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        add.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var input = new TextBox { PlaceholderText = T("memoryCorrectionPlaceholder"), MaxLength = 160 };
        AutomationProperties.SetName(input, T("memoryCorrections"));
        var save = Chip(T("memoryAdd"), "NomiChip", null, "MemoryAdd");
        void Add()
        {
            if (string.IsNullOrWhiteSpace(input.Text)) return;
            var value = input.Text.Trim();
            ChangeProfile(() => profile.Corrections.Add(value));
        }
        save.Click += (_, _) => Add();
        input.KeyDown += (_, args) => { if (args.Key == VirtualKey.Enter) { args.Handled = true; Add(); } };
        add.Children.Add(input);
        Grid.SetColumn(save, 1);
        add.Children.Add(save);
        stack.Children.Add(add);
        var forget = Chip(T("memoryForget"), "NomiGhost", null, "MemoryForget");
        forget.Click += (_, _) => ChangeProfile(() =>
        {
            profile.Signals.Clear();
            profile.Muted.Clear();
            profile.Dismissed.Clear();
            profile.Corrections.Clear();
            board.Dismissed.Clear();
        });
        stack.Children.Add(forget);
        var card = new Border { Child = stack };
        AutomationProperties.SetAutomationId(card, "Memory");
        SettingsAdd(card);
    }

    private void BuildData()
    {
        SettingsSection(T("dataSection"), T(SecureFile.Encrypts ? "dataHelp" : "dataHelpPlain"));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var export = Chip(T("dataExport"), "NomiChip", "\uEDE1", "DataExport");
        export.Click += async (_, _) => await ExportData();
        var erase = Chip(T("dataDelete"), "NomiGhost", "\uE74D", "DataDelete");
        erase.Click += async (_, _) => await DeleteData();
        row.Children.Add(export);
        row.Children.Add(erase);
        SettingsAdd(row);

        SettingsSection(T("aboutSection"));
        var links = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var feedback = Chip(T("feedback"), "NomiChip", "\uED15", "Feedback");
        feedback.Click += async (_, _) => await Launcher.LaunchUriAsync(new Uri(FeedbackUrl));
        links.Children.Add(feedback);
        var replay = Chip(T("oobeReplay"), "NomiChip", "", "ReplayOnboarding");
        replay.Click += (_, _) => ShowOnboarding(true);
        links.Children.Add(replay);
        SettingsAdd(links);
        BuildUpdates();
        SettingsAdd(Text(string.Format(CultureInfo.CurrentCulture, T("version"),
            typeof(App).Assembly.GetName().Version?.ToString(3) ?? "—"), tier.Small, "NomiInk3"));
    }

    private async Task ExportData()
    {
        try
        {
            var picker = new FileSavePicker { SuggestedFileName = $"nomi-{DateTimeOffset.Now:yyyy-MM-dd}" };
            picker.FileTypeChoices.Add("JSON", [".json"]);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            var file = await picker.PickSaveFileAsync();
            if (file is null) return;
            var source = profile.AgendaSource;
            profile.AgendaSource = null;
            string json;
            try
            {
                json = JsonSerializer.Serialize(new { exported = DateTimeOffset.Now, profile, tasks = board.Tasks, routines = routines.Items, history, conversations = threads.Threads, routing = routingLog.Entries },
                    new JsonSerializerOptions { WriteIndented = true });
            }
            finally
            {
                profile.AgendaSource = source;
            }
            await Windows.Storage.FileIO.WriteTextAsync(file, json);
            ShowToast(T("dataExported"), null, null);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            ShowToast(T("dataExportFailed"), null, null);
        }
    }

    private async Task DeleteData()
    {
        var dialog = new ContentDialog
        {
            Title = T("dataDeleteTitle"),
            Content = T("dataDeleteBody"),
            PrimaryButtonText = T("dataDeleteConfirm"),
            CloseButtonText = T("dataDeleteCancel"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Root.XamlRoot,
            RequestedTheme = Root.ActualTheme
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        CancelGeneration();
        board.Tasks.Clear();
        board.Dismissed.Clear();
        history.Clear();
        threads.Clear();
        openThread = null;
        nomiDocuments.Clear();
        ChatBox.Text = "";
        SecureFile.Delete(board.FilePath);
        SecureFile.Delete(HistoryStore.FilePath);
        SecureFile.Delete(profileStore.Path);
        routines.Items.Clear();
        readyRoutine = null;
        routineDraft = null;
        routinePhrase = "";
        rescue = null;
        SecureFile.Delete(routines.Path);
        SecureFile.Delete(agendaCache);
        routingLog.Clear();
        meetingsDate = default;
        todayMeetings = [];
        agendaFetched = null;
        agendaStatus = "";
        latest = null;
        updateStatus = "";
        try { if (Directory.Exists(StartupDiagnostics.DirectoryPath)) Directory.Delete(StartupDiagnostics.DirectoryPath, true); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        profile = new Profile { Language = language };
        AutoStart.Set(false);
        ApplyPresence();
        summary = false;
        SyncBoard();
        ApplyReading();
        Refresh();
        ShowToast(T("dataDeleted"), null, null);
        ShowOnboarding(true);
    }
}
