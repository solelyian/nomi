using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Nomi;

public sealed partial class MainWindow
{
    private UIElement ActionCards(ChatEntry entry)
    {
        var stack = new StackPanel { Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        AutomationProperties.SetName(stack, T("nomiPropose"));
        var head = Text(T("nomiPropose").ToUpper(CultureInfo.CurrentCulture), tier.Small, "NomiInk3");
        head.FontWeight = FontWeights.SemiBold;
        head.CharacterSpacing = 60;
        stack.Children.Add(head);
        foreach (var action in entry.Actions)
        {
            var task = action.TaskId is null ? null : board.Find(action.TaskId);
            var gone = action.TaskId is not null && (task is null || task.Column == Columns.Done && action.Kind != ChatActions.Create);
            var label = string.Format(CultureInfo.CurrentCulture, T(action.Kind switch
            {
                ChatActions.Postpone => "chatActPostpone", ChatActions.Split => "chatActSplit", ChatActions.Focus => "chatActFocus", _ => "chatActCreate"
            }), task?.Title ?? action.Title);
            var card = new Grid { ColumnSpacing = 12 };
            card.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            card.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            card.Children.Add(new FontIcon
            {
                Glyph = action.Done ? "\uE73E" : action.Kind switch { ChatActions.Postpone => "\uE916", ChatActions.Split => "\uE8C6", ChatActions.Focus => "\uE7B3", _ => "\uE710" },
                FontSize = 15, Foreground = Palette(action.Done ? "NomiAccent" : "NomiInk2"), VerticalAlignment = VerticalAlignment.Center
            });
            var title = Text(label, tier.Body);
            title.FontWeight = FontWeights.SemiBold;
            title.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(title, 1);
            card.Children.Add(title);
            var apply = Chip(action.Done ? T("chatActDone") : T("nomiApply"), action.Done ? "NomiGhost" : "NomiPrimary", null, $"NomiApply_{action.Kind}");
            AutomationProperties.SetName(apply, action.Done ? $"{label} · {T("chatActDone")}" : $"{T("nomiApply")} : {label}");
            apply.IsEnabled = !action.Done && !gone && nomiRun is null;
            if (gone && !action.Done) ToolTipService.SetToolTip(apply, T("chatActGone"));
            apply.Click += async (_, _) => await ApplyChatAction(action);
            Grid.SetColumn(apply, 2);
            card.Children.Add(apply);
            stack.Children.Add(new Border { Child = card, Padding = new Thickness(12, 10, 12, 10), CornerRadius = new CornerRadius(Tokens.RadiusCard), Background = Palette("NomiSurface2"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1) });
        }
        return stack;
    }

    private Button[] AnswerTools(ChatEntry entry)
    {
        var copy = RowTool("\uE8C8", T("nomiCopy"), "NomiCopy");
        copy.Click += (_, _) => CopyAnswer(entry);
        var details = RowTool("\uE946", T("nomiDetails"), "NomiDetails");
        details.Flyout = new Flyout { Content = DetailsView(entry) };
        return [copy, details];
    }

    private void CopyAnswer(ChatEntry entry)
    {
        var package = new DataPackage();
        package.SetText(entry.Text);
        Clipboard.SetContent(package);
        ShowToast(T("copied"), null, null);
    }

    private MenuFlyout AnswerMenu(ChatEntry entry, FrameworkElement target)
    {
        var menu = new MenuFlyout();
        var copy = new MenuFlyoutItem { Text = T("nomiCopy"), Icon = new FontIcon { Glyph = "\uE8C8" } };
        copy.Click += (_, _) => CopyAnswer(entry);
        var again = new MenuFlyoutItem { Text = T("nomiRegenerate"), Icon = new FontIcon { Glyph = "\uE72C" }, IsEnabled = nomiRun is null };
        again.Click += async (_, _) => await Regenerate(entry);
        menu.Items.Add(copy);
        menu.Items.Add(again);
        var details = new MenuFlyoutItem { Text = T("nomiDetails"), Icon = new FontIcon { Glyph = "" } };
        details.Click += (_, _) => new Flyout { Content = DetailsView(entry) }.ShowAt(target);
        menu.Items.Add(details);
        return menu;
    }

    private UIElement DetailsView(ChatEntry entry)
    {
        var grid = new Grid { ColumnSpacing = 16, RowSpacing = 6, MaxWidth = 420 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var rows = new (string, string)[]
        {
            ("nomiDetLevel", LevelName(entry.Level) + (entry.Reason == "routeChosen" ? "" : $" · {T("nomiByAuto")}")),
            ("nomiDetModel", entry.Model),
            ("nomiDetReading", entry.Documents.Length > 0 ? string.Join(", ", entry.Documents) : T("nomiDetNoDocument")),
            ("nomiDetWhy", entry.Reason.Length > 0 ? T(entry.Reason) : "—"),
            ("nomiDetCalc", entry.Steps.Contains(Steps.Calculate) ? T("nomiDetCalcEngine") : T("nomiDetNoCalc")),
            ("nomiDetDevice", inference.Accelerator.Length > 0 ? inference.Accelerator : T("nomiOnThisPc")),
            ("nomiDetTime", string.Format(CultureInfo.CurrentCulture, T("nomiSeconds"), entry.Seconds.ToString("0.#", CultureInfo.CurrentCulture)))
        };
        for (var index = 0; index < rows.Length; index++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var key = Text(T(rows[index].Item1), tier.Label, "NomiInk3");
            Grid.SetRow(key, index);
            var value = Text(rows[index].Item2, tier.Label);
            Grid.SetRow(value, index);
            Grid.SetColumn(value, 1);
            grid.Children.Add(key);
            grid.Children.Add(value);
        }
        var stack = new StackPanel { Spacing = 10 };
        AutomationProperties.SetName(stack, T("nomiDetails"));
        stack.Children.Add(grid);
        stack.Children.Add(Text(T("nomiDetPrivate"), tier.Small, "NomiInk3"));
        return Labeled(stack, T("nomiDetails"), "NomiDetailsPanel");
    }
}
