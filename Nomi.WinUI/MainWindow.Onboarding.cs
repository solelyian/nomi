using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.System;

namespace Nomi;

public sealed partial class MainWindow
{
    private Grid? onboarding;
    private StackPanel? onboardingBody;
    private StackPanel? onboardingRail;
    private Grid? onboardingFooter;
    private string onboardingStep = Onboarding.Welcome;
    private string onboardingTasks = "";

    private string StepTitle(string step) => T($"oobe-{step}");

    private string WelcomePreview(string mode)
    {
        var day = profile.Day;
        var start = day.At(Now, day.LunchEnd).AddMinutes(15);
        var now = day.At(Now, day.LunchStart).AddMinutes(-30);
        return mode == NumberModes.Figures
            ? string.Format(CultureInfo.CurrentCulture, T("welcomePreviewFigures"),
                Readable.Span(start, start.AddMinutes(40), now, mode, language, day), Readable.Duration(40, mode, language))
            : string.Format(CultureInfo.CurrentCulture, T("welcomePreview"),
                Readable.Clock(start, now, mode, language, day), Readable.Duration(40, mode, language));
    }

    private void ShowOnboarding(bool restart = false)
    {
        if (restart) profile.OnboardingStep = Onboarding.Welcome;
        onboardingStep = profile.OnboardingStep;
        if (onboarding is not null) Root.Children.Remove(onboarding);
        ClosePalette();
        CloseSheet();
        onboarding = new Grid { Background = Veil() };
        AutomationProperties.SetAutomationId(onboarding, "Onboarding");
        Grid.SetRow(onboarding, 1);
        Grid.SetRowSpan(onboarding, 15);
        Grid.SetColumnSpan(onboarding, 16);
        onboardingBody = new StackPanel { Spacing = 14 };
        onboardingRail = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
        onboardingFooter = new Grid { ColumnSpacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
        var column = new StackPanel { Spacing = 14, MaxWidth = 620, Margin = new Thickness(32), VerticalAlignment = VerticalAlignment.Center };
        column.Children.Add(onboardingBody);
        column.Children.Add(onboardingRail);
        column.Children.Add(onboardingFooter);
        onboarding.Children.Add(new ScrollViewer { Content = column, HorizontalScrollMode = ScrollMode.Disabled });

        onboarding.KeyDown += OnboardingKey;
        Root.Children.Add(onboarding);
        BuildOnboarding();
    }

    private void OnboardingKey(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Escape)
        {
            args.Handled = true;
            if (onboardingStep != Onboarding.Welcome) FinishOnboardingLater();
        }
        else if (args.Key == VirtualKey.Enter && args.OriginalSource is not (TextBox or Button or ComboBox or TimePicker))
        {
            args.Handled = true;
            NextOnboarding();
        }
    }

    private void GoToOnboarding(string step, string? focus = null)
    {
        onboardingStep = step;
        profile.OnboardingStep = step;
        SaveProfile();
        BuildOnboarding(focus);
    }

    private void NextOnboarding()
    {
        if (onboardingStep == Onboarding.Tasks) { CompleteOnboarding(); return; }
        if (Onboarding.Next(onboardingStep) is { } next) GoToOnboarding(next);
    }

    private void FinishOnboardingLater()
    {
        SaveProfile();
        CloseOnboarding();
        ShowToast(T("oobeLaterSaved"), null, null);
    }

    private void CloseOnboarding()
    {
        if (onboarding is not null) Root.Children.Remove(onboarding);
        onboarding = null;
        onboardingBody = null;
        Refresh();
    }

    private void CompleteOnboarding()
    {
        foreach (var title in Onboarding.TaskLines(onboardingTasks)) board.Add(ReadPhrase(title), Columns.Todo, null);
        onboardingTasks = "";
        profile.Onboarded = true;
        profile.OnboardingStep = Onboarding.Welcome;
        SaveProfile();
        board.Save();
        view = "today";
        CloseOnboarding();
        ShowToast(T("welcomeSaved"), null, null);
        if (!profile.TourShown) DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, ShowTour);
    }

    private void RefreshOnboarding()
    {
        if (onboarding is null) return;
        if (onboardingStep is "agenda") BuildOnboarding(FocusManager.GetFocusedElement(Root.XamlRoot) is FrameworkElement element ? AutomationProperties.GetAutomationId(element) : null);
    }

    private void BuildOnboarding(string? focus = null)
    {
        if (onboarding is null || onboardingBody is null || onboardingRail is null || onboardingFooter is null) return;
        onboarding.Background = Veil();
        welcomeResources.Bar = null;
        welcomeResources.Status = null;
        var index = Onboarding.Index(onboardingStep);

        onboardingRail.Children.Clear();
        AutomationProperties.SetName(onboardingRail, $"{T("oobeSteps")} {index + 1} / {Onboarding.Steps.Length}");
        for (var i = 0; i < Onboarding.Steps.Length; i++)
        {
            var step = Onboarding.Steps[i];
            var state = i < index ? T("oobeStepDone") : i == index ? T("oobeStepCurrent") : T("oobeStepNext");
            var dot = new Border
            {
                Width = i == index ? 24 : 8, Height = 8, CornerRadius = new CornerRadius(4), VerticalAlignment = VerticalAlignment.Center,
                Background = Palette(i == index ? "NomiAccent" : "NomiLineStrong")
            };
            if (i < index)
            {
                var jump = new Button { Content = dot, Style = (Style)Application.Current.Resources["NomiGhost"], Padding = new Thickness(2), MinWidth = 0, MinHeight = 0 };
                ToolTipService.SetToolTip(jump, StepTitle(step));
                AutomationProperties.SetName(jump, $"{StepTitle(step)}, {state}");
                AutomationProperties.SetAutomationId(jump, $"OnboardingRail_{step}");
                jump.Click += (_, _) => GoToOnboarding(step);
                onboardingRail.Children.Add(jump);
            }
            else
            {
                dot.Margin = new Thickness(2);
                AutomationProperties.SetName(dot, $"{StepTitle(step)}, {state}");
                onboardingRail.Children.Add(dot);
            }
        }

        onboardingBody.Children.Clear();
        if (onboardingStep is Onboarding.Welcome or Onboarding.Tasks) onboardingBody.Children.Add(Sun(onboardingStep == Onboarding.Welcome ? 96 : 64));
        var heading = Heading(T($"oobe-{onboardingStep}Title"), tier.Title * 1.1);
        heading.TextAlignment = TextAlignment.Center;
        heading.HorizontalAlignment = HorizontalAlignment.Center;
        AutomationProperties.SetAutomationId(heading, $"OnboardingStep_{onboardingStep}");
        onboardingBody.Children.Add(heading);
        var intro = Text(T($"oobe-{onboardingStep}Intro"), tier.Body, "NomiInk2");
        intro.TextAlignment = TextAlignment.Center;
        intro.HorizontalAlignment = HorizontalAlignment.Center;
        intro.TextWrapping = TextWrapping.WrapWholeWords;
        onboardingBody.Children.Add(intro);
        switch (onboardingStep)
        {
            case Onboarding.Welcome: BuildWelcomeStep(); break;
            case "reading": BuildReadingStep(); break;
            case "numbers": BuildNumbersStep(); break;
            case "day": BuildDayStep(); break;
            case "pace": BuildPaceStep(); break;
            case "model": BuildModelStep(); break;
            case "presence": BuildPresenceStep(); break;
            case "agenda": onboardingBody.Children.Add(AgendaCard()); break;
            case "data": BuildDataStep(); break;
            case Onboarding.Tasks: BuildTasksStep(); break;
        }

        onboardingFooter.Children.Clear();
        onboardingFooter.ColumnDefinitions.Clear();
        foreach (var width in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto })
            onboardingFooter.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        void Add(Button button, int column) { Grid.SetColumn(button, column); onboardingFooter.Children.Add(button); }
        if (Onboarding.Previous(onboardingStep) is { } previous)
        {
            var back = Chip(T("oobeBack"), "NomiGhost", "\uE72B", "OnboardingBack");
            back.Click += (_, _) => GoToOnboarding(previous);
            Add(back, 0);
            var later = Chip(T("oobeLater"), "NomiGhost", null, "OnboardingLater");
            later.Click += (_, _) => FinishOnboardingLater();
            Add(later, 1);
        }
        if (Onboarding.CanSkip(onboardingStep) && onboardingStep is not ("data" or Onboarding.Tasks))
        {
            var skip = Chip(T("oobeSkip"), "NomiChip", null, "OnboardingSkip");
            skip.Click += (_, _) => NextOnboarding();
            Add(skip, 3);
        }
        var nextLabel = onboardingStep switch
        {
            Onboarding.Welcome => T("welcomeStart"),
            "data" => T("oobeUnderstood"),
            Onboarding.Tasks => T("oobeFinish"),
            _ => T("oobeContinue")
        };
        var next = Primary(nextLabel, "OnboardingNext");
        next.Click += (_, _) => NextOnboarding();
        Add(next, 4);

        Title = $"Nomi — {StepTitle(onboardingStep)}";
        Reveal(onboardingBody, 8);
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (onboardingBody is null) return;
            var target = focus is null ? null : FindById(onboardingBody, focus);
            target ??= FindFirstInput(onboardingBody) ?? next;
            if (target is Control control) control.Focus(FocusState.Programmatic);
            if (FrameworkElementAutomationPeer.FromElement(heading) is { } peer)
                peer.RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, $"{StepTitle(onboardingStep)}. {heading.Text}", "OnboardingStep");
        });
    }

    private AcrylicBrush Veil()
    {
        var canvas = Palette("NomiCanvas") is SolidColorBrush solid ? solid.Color : Microsoft.UI.Colors.White;
        return new AcrylicBrush { TintColor = canvas, TintOpacity = 0.7, TintLuminosityOpacity = 0.9, FallbackColor = canvas };
    }

    private Ellipse Sun(double size)
    {
        static Windows.UI.Color Of(Brush brush) => brush is SolidColorBrush solid ? solid.Color : Microsoft.UI.Colors.Orange;
        var light = new RadialGradientBrush { Center = new Windows.Foundation.Point(0.38, 0.34), GradientOrigin = new Windows.Foundation.Point(0.38, 0.34), RadiusX = 0.9, RadiusY = 0.9 };
        light.GradientStops.Add(new GradientStop { Color = Microsoft.UI.Colors.White, Offset = 0 });
        light.GradientStops.Add(new GradientStop { Color = Of(Palette("NomiLumiere")), Offset = 0.38 });
        light.GradientStops.Add(new GradientStop { Color = Of(Palette("NomiAccent")), Offset = 1 });
        var sun = new Ellipse { Width = size, Height = size, Fill = light, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) };
        AutomationProperties.SetAccessibilityView(sun, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        return sun;
    }

    private static FrameworkElement? FindById(DependencyObject root, string id)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is FrameworkElement element && AutomationProperties.GetAutomationId(element) == id) return element;
            if (FindById(child, id) is { } found) return found;
        }
        return null;
    }

    private static Control? FindFirstInput(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is RadioButton or TextBox or ToggleSwitch or ComboBox or TimePicker or ToggleButton or Button && child is Control { IsEnabled: true, IsTabStop: true } control) return control;
            if (FindFirstInput(child) is { } found) return found;
        }
        return null;
    }

    private void ApplyOnboarding(Action change, string focus) => DispatcherQueue.TryEnqueue(() =>
    {
        if (onboarding is null) return;
        change();
        SaveProfile();
        ApplyReading();
        ApplyPresence();
        Refresh();
        BuildOnboarding(focus);
    });

    private void OnboardingChoice(string id, string label, string help, string[] options, int selected, Action<int> changed)
    {
        var header = new StackPanel { Spacing = 2 };
        var title = Text(label, tier.Body);
        title.FontWeight = FontWeights.SemiBold;
        header.Children.Add(title);
        if (help.Length > 0) header.Children.Add(Text(help, tier.Label, "NomiInk3"));
        var choice = new RadioButtons { Header = header, MaxColumns = Math.Min(options.Length, 3), SelectedIndex = selected };
        foreach (var option in options) choice.Items.Add(option);
        foreach (var state in new[] { "", "PointerOver", "Pressed" })
        {
            choice.Resources[$"RadioButtonOuterEllipseCheckedStroke{state}"] = Palette("NomiAccent");
            choice.Resources[$"RadioButtonOuterEllipseCheckedFill{state}"] = Palette("NomiAccent");
        }
        AutomationProperties.SetName(choice, label);
        AutomationProperties.SetAutomationId(choice, id);
        choice.SelectionChanged += (_, _) =>
        {
            if (choice.SelectedIndex < 0 || choice.SelectedIndex == selected) return;
            var value = choice.SelectedIndex;
            ApplyOnboarding(() => changed(value), id);
        };
        onboardingBody!.Children.Add(choice);
    }

    private void OnboardingSwitch(string id, string label, string help, bool value, Action<bool> changed)
    {
        var card = new Border { Style = (Style)Application.Current.Resources["NomiCard"], Padding = new Thickness(18, 12, 18, 12) };
        var grid = new Grid { ColumnSpacing = 16 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        var title = Text(label, tier.Body);
        title.FontWeight = FontWeights.SemiBold;
        text.Children.Add(title);
        text.Children.Add(Text(help, tier.Small, "NomiInk3"));
        grid.Children.Add(text);
        var toggle = new ToggleSwitch { IsOn = value, OnContent = T("on"), OffContent = T("off"), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(toggle, label);
        AutomationProperties.SetHelpText(toggle, help);
        AutomationProperties.SetAutomationId(toggle, id);
        toggle.Toggled += (_, _) => { if (toggle.IsOn != value) ApplyOnboarding(() => changed(toggle.IsOn), id); };
        Grid.SetColumn(toggle, 1);
        grid.Children.Add(toggle);
        card.Child = grid;
        onboardingBody!.Children.Add(card);
    }

    private void BuildWelcomeStep()
    {
        var tagline = Text(T("oobeTagline"), tier.Heading, "NomiAccent");
        tagline.FontWeight = FontWeights.SemiBold;
        tagline.TextAlignment = TextAlignment.Center;
        tagline.HorizontalAlignment = HorizontalAlignment.Center;
        onboardingBody!.Children.Insert(onboardingBody.Children.Count - 1, tagline);
        OnboardingChoice("OnboardingLanguage", T("language"), T("oobeLanguageHelp"), Languages.Names, Languages.IndexOf(language), value =>
        {
            CancelGeneration();
            language = Languages.All[value].Code;
        });
        onboardingBody.Children.Add(Text(T("oobeWelcomeNote"), tier.Label, "NomiInk3"));
    }

    private void BuildReadingStep()
    {
        var theme = profile.Theme switch { "light" => 1, "dark" => 2, _ => 0 };
        OnboardingChoice("OnboardingTheme", T("theme"), T("themeHelp"), [T("themeSystem"), T("themeLight"), T("themeDark")], theme, value =>
        {
            profile.Theme = value switch { 1 => "light", 2 => "dark", _ => "system" };
            Root.RequestedTheme = value switch { 1 => ElementTheme.Light, 2 => ElementTheme.Dark, _ => ElementTheme.Default };
        });
        OnboardingChoice("OnboardingSpacing", T("spacing"), T("spacingHelp"), [T("spacingStandard"), T("spacingAiry")], profile.Spacing == "airy" ? 1 : 0,
            value => profile.Spacing = value == 1 ? "airy" : "standard");
        OnboardingChoice("OnboardingContrast", T("contrast"), T("contrastHelp"), [T("contrastStandard"), T("contrastStrong")], profile.Contrast == "strong" ? 1 : 0,
            value => profile.Contrast = value == 1 ? "strong" : "standard");
        OnboardingChoice("OnboardingMotion", T("motionSetting"), T("motionHelp"), [T("motionSystem"), T("motionReduced")], profile.Motion == "reduced" ? 1 : 0,
            value => profile.Motion = value == 1 ? "reduced" : "system");
        var sample = new StackPanel { Spacing = 6 };
        var title = Text(T("welcomeTask"), tier.Body);
        title.FontWeight = FontWeights.SemiBold;
        sample.Children.Add(title);
        sample.Children.Add(Text(T("oobeReadingSample"), tier.Body));
        sample.Children.Add(Text(T("oobeReadingSampleNote"), tier.Label, "NomiInk3"));
        onboardingBody!.Children.Add(Glass(sample, 18));
    }

    private void BuildNumbersStep()
    {
        var modes = NumberModes.All;
        OnboardingChoice("OnboardingNumbers", T("welcomeTitle"), "", [.. modes.Select(NumberModeName)], Array.IndexOf(modes, profile.Numbers),
            value => profile.Numbers = modes[value]);
        var sample = new StackPanel { Spacing = 6 };
        var task = Text(T("welcomeTask"), tier.Body);
        task.FontWeight = FontWeights.SemiBold;
        sample.Children.Add(task);
        var preview = Text(WelcomePreview(profile.Numbers), tier.Body);
        AutomationProperties.SetLiveSetting(preview, AutomationLiveSetting.Polite);
        sample.Children.Add(preview);
        onboardingBody!.Children.Add(Glass(sample, 18));
        onboardingBody.Children.Add(Text(T("welcomeNote"), tier.Label, "NomiInk3"));
    }

    private void BuildDayStep()
    {
        var day = profile.Day;
        var grid = new Grid { ColumnSpacing = 16, RowSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition());
        grid.RowDefinitions.Add(new RowDefinition());
        void Picker(string key, TimeSpan value, int row, int column, Func<TimeSpan, Day> change)
        {
            var picker = new TimePicker { Header = T(key), ClockIdentifier = "24HourClock", MinuteIncrement = 5, Time = value, HorizontalAlignment = HorizontalAlignment.Stretch };
            var id = $"OnboardingDay_{key}";
            AutomationProperties.SetName(picker, T(key));
            AutomationProperties.SetAutomationId(picker, id);
            picker.TimeChanged += (_, args) =>
            {
                var next = change(args.NewTime);
                if (!next.Valid) { ShowToast(T("dayInvalid"), null, null); picker.Time = args.OldTime; return; }
                ApplyOnboarding(() =>
                {
                    profile.DayStart = next.Start;
                    profile.LunchStart = next.LunchStart;
                    profile.LunchEnd = next.LunchEnd;
                    profile.DayEnd = next.End;
                }, id);
            };
            Grid.SetRow(picker, row);
            Grid.SetColumn(picker, column);
            grid.Children.Add(picker);
        }
        Picker("dayStart", day.Start, 0, 0, value => day with { Start = value });
        Picker("dayEnd", day.End, 0, 1, value => day with { End = value });
        Picker("lunchStart", day.LunchStart, 1, 0, value => day with { LunchStart = value });
        Picker("lunchEnd", day.LunchEnd, 1, 1, value => day with { LunchEnd = value });
        onboardingBody!.Children.Add(grid);

        var label = Text(T("oobeWorkingDays"), tier.Body);
        label.FontWeight = FontWeights.SemiBold;
        label.Margin = new Thickness(0, 8, 0, 0);
        onboardingBody.Children.Add(label);
        var days = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AutomationProperties.SetName(days, T("oobeWorkingDays"));
        var culture = Languages.Get(language).Culture;
        foreach (var weekday in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday })
        {
            var on = profile.WorkingDays.Contains(weekday);
            var full = culture.TextInfo.ToTitleCase(culture.DateTimeFormat.GetDayName(weekday));
            var toggle = new ToggleButton { Content = culture.TextInfo.ToTitleCase(culture.DateTimeFormat.GetAbbreviatedDayName(weekday)), IsChecked = on, MinWidth = 56, CornerRadius = new CornerRadius(Tokens.RadiusField) };
            var id = $"OnboardingWorkday_{weekday}";
            AutomationProperties.SetName(toggle, full);
            AutomationProperties.SetAutomationId(toggle, id);
            void Changed(object sender, RoutedEventArgs args)
            {
                if (toggle.IsChecked == on) return;
                if (on && profile.WorkingDays.Count == 1) { toggle.IsChecked = true; ShowToast(T("oobeWorkingDaysOne"), null, null); return; }
                ApplyOnboarding(() =>
                {
                    if (on) profile.WorkingDays.Remove(weekday);
                    else profile.WorkingDays.Add(weekday);
                    profile.Normalize();
                }, id);
            }
            toggle.Checked += Changed;
            toggle.Unchecked += Changed;
            days.Children.Add(toggle);
        }
        onboardingBody.Children.Add(days);
        onboardingBody.Children.Add(Text(T("oobeDayNote"), tier.Label, "NomiInk3"));
    }

    private void BuildPaceStep()
    {
        OnboardingChoice("OnboardingStepSize", T("stepSize"), T("stepSizeHelp"), [T("stepSmall"), T("stepMedium")], profile.StepSize == "medium" ? 1 : 0,
            value => profile.StepSize = value == 1 ? "medium" : "small");
        OnboardingChoice("OnboardingResponse", T("response"), T("responseHelp"), [T("steps"), T("summary")], summary ? 1 : 0,
            value => summary = value == 1);
        OnboardingSwitch("OnboardingCalm", T("calm"), T("calmHelp"), profile.Calm, value => profile.Calm = value);
        OnboardingSwitch("OnboardingChain", T("chain"), T("chainHelp"), profile.Chain, value => profile.Chain = value);
    }

    private void BuildPresenceStep()
    {
        OnboardingSwitch("OnboardingKeepRunning", T("keepRunning"), T("keepRunningHelp"), profile.KeepRunning, value => profile.KeepRunning = value);
        OnboardingSwitch("OnboardingCapture", T("captureShortcut"), T("captureShortcutHelp"), profile.CaptureHotKey, value => profile.CaptureHotKey = value);
        OnboardingSwitch("OnboardingNotifications", T("notifications"), T("notificationsHelp"), profile.Notifications, value => profile.Notifications = value);
        OnboardingSwitch("OnboardingAutoStart", T("startWithWindows"), T("startWithWindowsHelp"), AutoStart.Enabled, value => AutoStart.Set(value));
        OnboardingSwitch("OnboardingUpdates", T("updatesSetting"), T("updatesHelp"), profile.CheckUpdates, value => profile.CheckUpdates = value);
    }

    private void BuildDataStep()
    {
        var list = new StackPanel { Spacing = 14 };
        foreach (var (glyph, key) in new[] { ("\uE7EF", "oobeDataLocal"), ("\uE72E", "oobeDataEncrypted"), ("\uE8F1", "oobeDataMemory"), ("\uEDE1", "oobeDataExport") })
        {
            var row = new Grid { ColumnSpacing = 14 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 18, Foreground = Palette("NomiAccent"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0) });
            var text = new StackPanel { Spacing = 2 };
            var title = Text(T(key), tier.Body);
            title.FontWeight = FontWeights.SemiBold;
            text.Children.Add(title);
            text.Children.Add(Text(T($"{key}Help"), tier.Label, "NomiInk2"));
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            list.Children.Add(row);
        }
        onboardingBody!.Children.Add(Glass(list, 22));
    }

    private void BuildModelStep()
    {
        var points = new StackPanel { Spacing = 10 };
        foreach (var key in new[] { "oobeModelOffline", "oobeModelPrivate" })
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            row.Children.Add(new FontIcon { Glyph = "\uE73E", FontSize = 13, Foreground = Palette("NomiAccent") });
            row.Children.Add(Text(T(key), tier.Body, "NomiInk2"));
            points.Children.Add(row);
        }
        onboardingBody!.Children.Add(points);
        // Side by side when there is room, so the download and the hardware check are both in view.
        var cards = new Grid { ColumnSpacing = 16, RowSpacing = 16 };
        var resources = Glass(ResourcesCard(welcomeResources, NextOnboarding), 22, true);
        var machine = HardwareCard();
        resources.VerticalAlignment = VerticalAlignment.Top;
        machine.VerticalAlignment = VerticalAlignment.Top;
        cards.Children.Add(resources);
        cards.Children.Add(machine);
        void Arrange(double width)
        {
            var wide = width >= 760;
            cards.ColumnDefinitions.Clear();
            cards.RowDefinitions.Clear();
            cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(wide ? 1.15 : 1, GridUnitType.Star) });
            if (wide) cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cards.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (!wide) cards.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(machine, wide ? 1 : 0);
            Grid.SetRow(machine, wide ? 0 : 1);
        }
        Arrange(0);
        cards.SizeChanged += (_, e) =>
        {
            if (e.PreviousSize.Width >= 760 != e.NewSize.Width >= 760 || e.PreviousSize.Width == 0) Arrange(e.NewSize.Width);
        };
        onboardingBody.Children.Add(cards);
    }

    private void UpdateOnboardingModel()
    {
        if (onboarding is null || onboardingStep != "model") return;
        var items = ResourceItems();
        if (ResourcesKey(items) != welcomeResources.Key)
        {
            var focused = FocusManager.GetFocusedElement(Root.XamlRoot) is FrameworkElement element ? AutomationProperties.GetAutomationId(element) : null;
            BuildOnboarding(focused is "OnboardingDownload" or "OnboardingModelPause" ? null : focused);
            return;
        }
        RefreshResources(welcomeResources, items);
    }

    private void BuildTasksStep()
    {
        var box = new TextBox
        {
            Text = onboardingTasks,
            PlaceholderText = T("oobeTasksHint"),
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 140,
            CornerRadius = new CornerRadius(Tokens.RadiusControl),
            BorderThickness = new Thickness(1),
            BorderBrush = Palette("NomiLine"),
            Background = Palette("NomiSurface")
        };
        AutomationProperties.SetName(box, T("oobe-tasksTitle"));
        AutomationProperties.SetHelpText(box, T("oobeTasksHelp"));
        AutomationProperties.SetAutomationId(box, "OnboardingTasks");
        var finish = new KeyboardAccelerator { Key = VirtualKey.Enter, Modifiers = VirtualKeyModifiers.Control };
        finish.Invoked += (_, args) => { args.Handled = true; onboardingTasks = box.Text; CompleteOnboarding(); };
        box.KeyboardAccelerators.Add(finish);
        var count = Text("", tier.Label, "NomiInk3");
        AutomationProperties.SetLiveSetting(count, AutomationLiveSetting.Polite);
        void Count()
        {
            var lines = Onboarding.TaskLines(box.Text).Count;
            count.Text = lines == 0 ? T("oobeTasksNone") : lines == 1 ? T("oobeTasksOne") : string.Format(CultureInfo.CurrentCulture, T("oobeTasksMany"), lines);
        }
        box.TextChanged += (_, _) => { onboardingTasks = box.Text; Count(); };
        Count();
        onboardingBody!.Children.Add(box);
        onboardingBody.Children.Add(count);
        onboardingBody.Children.Add(Text(T("oobeTasksHelp"), tier.Label, "NomiInk3"));
    }

    private void ShowTour()
    {
        profile.TourShown = true;
        SaveProfile();
        ShowToast(T("oobeTour"), null, null);
    }
}
