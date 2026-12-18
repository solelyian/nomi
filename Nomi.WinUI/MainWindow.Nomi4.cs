using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Nomi;

public sealed partial class MainWindow
{
    private string LevelName(string level) => T(level switch { Levels.Fast => "nomiLevelFast", Levels.Applied => "nomiLevelApplied", Levels.Deep => "nomiLevelDeep", _ => "nomiLevelAuto" });

    private ToggleButton? nomiFirstPill;

    private UIElement NomiComposer()
    {
        var stack = new StackPanel { Spacing = 8, Margin = new Thickness(0, 6, 0, 0) };
        if (nomiDocuments.Count > 0)
        {
            var files = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            foreach (var document in nomiDocuments.ToArray())
            {
                var chip = Chip(document.Name, "NomiChip", "\uE8A5", "NomiDocument");
                AutomationProperties.SetName(chip, string.Format(CultureInfo.CurrentCulture, T("nomiRemoveDocument"), document.Name));
                chip.Click += (_, _) => { nomiDocuments.Remove(document); BuildNomi(); };
                files.Children.Add(chip);
            }
            stack.Children.Add(files);
        }
        var row = new Grid { ColumnSpacing = 6 };
        foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        var pills = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(pills, T("nomiLevel"));
        foreach (var level in Levels.All)
        {
            var pill = LevelPill(level);
            if (pills.Children.Count == 0) nomiFirstPill = pill;
            pill.Click += (_, _) =>
            {
                nomiLevel = level;
                foreach (var other in pills.Children.OfType<ToggleButton>()) other.IsChecked = (string)other.Tag == level;
            };
            pills.Children.Add(pill);
        }
        row.Children.Add(pills);
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        var running = nomiRun is not null;
        var attach = RowTool("\uE723", T("nomiAttach"), "NomiAttach");
        attach.IsEnabled = !running;
        attach.Click += async (_, _) => await AttachNomiDocuments();
        tools.Children.Add(attach);
        var count = ChatContextNow().Count;
        var seen = chatHidden ? T("chatHidden") : string.Format(CultureInfo.CurrentCulture, T(count == 1 ? "nomiTasksVisibleOne" : "nomiTasksVisible"), count);
        var sees = RowTool(chatHidden ? "\uE72E" : "\uE8FD", $"{seen} · {(chatHidden ? T("chatShow") : T("chatHide"))}", "NomiContext");
        sees.Click += (_, _) => { chatHidden = !chatHidden; BuildNomi(); };
        tools.Children.Add(sees);
        if (!historyShown || tier.Name != Tokens.Wide.Name)
        {
            var history = RowTool("\uE81C", historyShown ? T("nomiHideHistory") : T("nomiShowHistory"), "NomiHistoryToggle");
            history.Click += (_, _) => { historyShown = !historyShown; BuildNomi(); };
            tools.Children.Add(history);
        }
        if (openThread is not null)
        {
            var fresh = RowTool("\uE710", T("chatNew"), "NomiNewTop");
            fresh.IsEnabled = !running;
            fresh.Click += (_, _) => NewThread();
            tools.Children.Add(fresh);
        }
        var answer = openThread?.Items.LastOrDefault();
        if (!running && answer is { Role: "nomi", Failed: false })
        {
            foreach (var tool in AnswerTools(answer)) tools.Children.Add(tool);
        }
        if (running || answer is { Role: "nomi" })
        {
            var replay = new Button
            {
                Content = running ? T("stop") : T("nomiReplay"), Style = (Style)Application.Current.Resources["NomiGhost"], FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.Medium,
                Padding = new Thickness(10, 5, 10, 5), MinHeight = 0, CornerRadius = new CornerRadius(Tokens.RadiusControl), Foreground = Palette("NomiInk"), Margin = new Thickness(4, 0, 0, 0)
            };
            AutomationProperties.SetAutomationId(replay, running ? "NomiStop" : "NomiRegenerate");
            replay.Click += async (_, _) =>
            {
                if (nomiRun is not null) nomiRun.Cancel();
                else if (answer is not null) await Regenerate(answer);
            };
            tools.Children.Add(replay);
        }
        Grid.SetColumn(tools, 2);
        row.Children.Add(tools);
        stack.Children.Add(row);
        return stack;
    }

    private ToggleButton LevelPill(string level)
    {
        var pill = new ToggleButton
        {
            Content = LevelName(level), Tag = level, IsChecked = nomiLevel == level, FontSize = 12, Padding = new Thickness(11, 4, 11, 4), MinHeight = 0, MinWidth = 0,
            CornerRadius = new CornerRadius(99), BorderThickness = new Thickness(1), BorderBrush = Palette("NomiLine"), Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Foreground = Palette("NomiInk2")
        };
        foreach (var state in new[] { "", "PointerOver", "Pressed" })
        {
            pill.Resources[$"ToggleButtonBorderBrush{state}"] = Palette("NomiLine");
            pill.Resources[$"ToggleButtonForeground{state}"] = Palette("NomiInk2");
        }
        pill.Resources["ToggleButtonBackground"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (var state in new[] { "Checked", "CheckedPointerOver", "CheckedPressed" })
        {
            pill.Resources[$"ToggleButtonBackground{state}"] = Palette("NomiInk");
            pill.Resources[$"ToggleButtonForeground{state}"] = Palette("NomiCanvas");
            pill.Resources[$"ToggleButtonBorderBrush{state}"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        }
        AutomationProperties.SetName(pill, $"{T("nomiLevel")} : {LevelName(level)}");
        AutomationProperties.SetHelpText(pill, T($"{LevelKey(level)}Help"));
        AutomationProperties.SetAutomationId(pill, $"NomiLevel_{level}");
        ToolTipService.SetToolTip(pill, T($"{LevelKey(level)}Help"));
        return pill;
    }

    private Button RowTool(string glyph, string name, string id)
    {
        var button = new Button { Content = new FontIcon { Glyph = glyph, FontSize = 13 }, Style = (Style)Application.Current.Resources["NomiGhost"], Width = 30, Height = 30, Padding = new Thickness(0), MinHeight = 0, Foreground = Palette("NomiInk3") };
        AutomationProperties.SetName(button, name);
        AutomationProperties.SetAutomationId(button, id);
        ToolTipService.SetToolTip(button, name);
        return button;
    }

    private static string LevelKey(string level) => level switch { Levels.Fast => "nomiLevelFast", Levels.Applied => "nomiLevelApplied", Levels.Deep => "nomiLevelDeep", _ => "nomiLevelAuto" };
}
