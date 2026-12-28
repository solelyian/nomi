using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Nomi;

public sealed partial class MainWindow
{
    private readonly ThreadStore threads = LoadThreads();
    private ChatThread? openThread;
    private string nomiLevel = Levels.Auto;
    private bool historyShown = true;
    private bool historySearch;
    private bool historyFocus;
    private bool nomiOpened;
    private string historyQuery = "";
    private readonly List<AttachedDocument> nomiDocuments = [];
    private CancellationTokenSource? nomiRun;
    private ChatEntry? liveEntry;
    private int liveStep;

    private static ThreadStore LoadThreads()
    {
        var store = new ThreadStore();
        store.Load();
        return store;
    }

    private void BuildNomi()
    {
        if (!nomiOpened)
        {
            nomiOpened = true;
            openThread ??= threads.Threads.FirstOrDefault();
        }
        NomiPanel.Children.Clear();
        NomiPanel.ColumnDefinitions.Clear();
        NomiPanel.RowDefinitions.Clear();
        NomiPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(historyShown ? 220 : 0) });
        NomiPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        NomiPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        NomiPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        NomiPanel.ColumnSpacing = historyShown ? tier.Gap : 0;
        NomiKeys();
        var top = new StackPanel();
        var heading = new TextBlock { Text = openThread?.Title ?? "Nomi", Height = 1, Opacity = 0, IsHitTestVisible = false };
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level1);
        top.Children.Add(heading);
        Grid.SetColumnSpan(top, 2);
        NomiPanel.Children.Add(top);
        if (historyShown)
        {
            var history = HistoryColumn();
            Grid.SetRow(history, 1);
            NomiPanel.Children.Add(history);
        }
        nomiNoModel = !inference.HasModel && !inference.Ready;
        nomiResources.Host = null;
        if (!nomiNoModel || openThread is not null)
        {
            var banner = new Border { Child = ResourcesBanner() };
            banner.Visibility = banner.Child is null ? Visibility.Collapsed : Visibility.Visible;
            nomiResources.Host = banner;
            top.Children.Add(banner);
        }
        var body = (FrameworkElement)(nomiNoModel && openThread is null ? NoModelState() : openThread is null ? NomiWelcome() : NomiThread(openThread));
        Grid.SetRow(body, 1);
        Grid.SetColumn(body, 1);
        NomiPanel.Children.Add(body);
        RefreshChatBar();
    }

    private void NomiKeys()
    {
        if (NomiPanel.KeyboardAccelerators.Count > 0) return;
        var deep = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = Windows.System.VirtualKey.R, Modifiers = Windows.System.VirtualKeyModifiers.Control };
        deep.Invoked += (_, args) => { args.Handled = true; ToggleDeepLevel(); };
        NomiPanel.KeyboardAccelerators.Add(deep);
        var escape = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = Windows.System.VirtualKey.Escape };
        escape.Invoked += (_, args) => { if (nomiRun is not null) { args.Handled = true; nomiRun.Cancel(); } };
        NomiPanel.KeyboardAccelerators.Add(escape);
    }

    private FrameworkElement HistoryColumn()
    {
        var grid = new Grid { RowSpacing = 4 };
        foreach (var height in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
            grid.RowDefinitions.Add(new RowDefinition { Height = height });
        var list = new StackPanel { Spacing = 0 };
        if (historySearch)
        {
            var search = new TextBox { PlaceholderText = T("nomiSearchPlaceholder"), Text = historyQuery, FontSize = tier.Label, CornerRadius = new CornerRadius(Tokens.RadiusControl), Margin = new Thickness(0, 0, 0, 6) };
            AutomationProperties.SetName(search, T("nomiSearch"));
            AutomationProperties.SetAutomationId(search, "NomiSearchBox");
            search.TextChanged += (_, _) => { historyQuery = search.Text; FillHistory(list); };
            search.Loaded += (_, _) => { if (historyFocus) { historyFocus = false; search.Focus(FocusState.Programmatic); } };
            grid.Children.Add(search);
        }
        var scroll = new ScrollViewer { Content = list, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        AutomationProperties.SetName(list, T("nomiConversations"));
        AutomationProperties.SetHelpText(list, T("nomiEncrypted"));
        Grid.SetRow(scroll, 1);
        grid.Children.Add(scroll);
        FillHistory(list);
        var foot = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(0, 0, 0, 2) };
        var fresh = Chip(T("chatNew"), "NomiGhost", "\uE710", "NomiNew");
        fresh.FontSize = tier.Label;
        fresh.Padding = new Thickness(8, 6, 10, 6);
        fresh.Click += (_, _) => NewThread();
        foot.Children.Add(fresh);
        var find = new Button { Content = new FontIcon { Glyph = "\uE721", FontSize = 13 }, Style = (Style)Application.Current.Resources["NomiGhost"], Width = 30, Height = 30, Padding = new Thickness(0) };
        AutomationProperties.SetName(find, T("nomiSearch"));
        AutomationProperties.SetAutomationId(find, "NomiSearch");
        ToolTipService.SetToolTip(find, T("nomiSearch"));
        find.Click += (_, _) =>
        {
            historySearch = !historySearch;
            historyFocus = historySearch;
            if (!historySearch) historyQuery = "";
            BuildNomi();
        };
        foot.Children.Add(find);
        Grid.SetRow(foot, 2);
        grid.Children.Add(foot);
        return grid;
    }
}
