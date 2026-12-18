using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Nomi;

public sealed partial class MainWindow
{
    private void FillHistory(StackPanel list)
    {
        list.Children.Clear();
        var items = threads.Search(historyQuery).ToList();
        if (items.Count == 0)
        {
            list.Children.Add(Text(threads.Threads.Count == 0 ? T("nomiNoConversations") : T("nomiNoMatch"), tier.Label, "NomiInk3"));
            return;
        }
        string? group = null;
        foreach (var thread in items)
        {
            var when = HistoryGroup(thread.Updated);
            if (when != group)
            {
                group = when;
                var head = Text(when, tier.Label, "NomiInk3");
                head.FontWeight = FontWeights.SemiBold;
                head.Margin = new Thickness(8, list.Children.Count == 0 ? 4 : 18, 8, 10);
                AutomationProperties.SetHeadingLevel(head, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
                list.Children.Add(head);
            }
            list.Children.Add(HistoryItem(thread));
        }
    }

    private string HistoryGroup(DateTimeOffset time)
    {
        var days = (Now.Date - time.ToLocalTime().Date).TotalDays;
        return days < 1 ? T("today") : days < 7 ? T("nomiThisWeek") : T("nomiEarlier");
    }

    private UIElement HistoryItem(ChatThread thread)
    {
        var selected = thread == openThread;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new TextBlock { Text = thread.Title, FontSize = tier.Label, FontFamily = readingFont, FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Palette(selected ? "NomiInk" : "NomiInk2") };
        var open = new Button { Content = title, Style = (Style)Application.Current.Resources["NomiGhost"], HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(8), MinHeight = 0, CornerRadius = new CornerRadius(8) };
        Grid.SetColumnSpan(open, 2);
        AutomationProperties.SetName(open, thread.Title);
        AutomationProperties.SetAutomationId(open, "NomiThread");
        if (selected) AutomationProperties.SetItemStatus(open, T("nomiCurrent"));
        open.Click += (_, _) => OpenThread(thread);
        grid.Children.Add(open);
        var more = new Button { Content = new FontIcon { Glyph = "\uE712", FontSize = 12 }, Style = (Style)Application.Current.Resources["NomiGhost"], Width = 26, Height = 26, Padding = new Thickness(0), MinHeight = 0, Opacity = selected ? 1 : 0, Margin = new Thickness(0, 0, 2, 0) };
        grid.PointerEntered += (_, _) => more.Opacity = 1;
        grid.PointerExited += (_, _) => more.Opacity = selected || more.FocusState != FocusState.Unfocused ? 1 : 0;
        more.GotFocus += (_, _) => more.Opacity = 1;
        more.LostFocus += (_, _) => more.Opacity = selected ? 1 : 0;
        AutomationProperties.SetName(more, string.Format(CultureInfo.CurrentCulture, T("nomiOptions"), thread.Title));
        var menu = new MenuFlyout();
        var rename = new MenuFlyoutItem { Text = T("nomiRename"), Icon = new FontIcon { Glyph = "\uE70F" } };
        rename.Click += (_, _) => RenameThread(thread, more);
        var delete = new MenuFlyoutItem { Text = T("nomiDelete"), Icon = new FontIcon { Glyph = "\uE74D" } };
        delete.Click += (_, _) => DeleteThread(thread);
        menu.Items.Add(rename);
        menu.Items.Add(delete);
        more.Flyout = menu;
        Grid.SetColumn(more, 1);
        grid.Children.Add(more);
        return grid;
    }
}
