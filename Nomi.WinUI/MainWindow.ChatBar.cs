using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

namespace Nomi;

public sealed partial class MainWindow
{
    private Button? chatSend;
    private Button? chatAttach;
    private bool chatShown;

    private double ThreadClearance => Math.Max(96, ChatBar.ActualHeight + 40);

    private void MorphCommandBar()
    {
        if (chatSend is null) BuildChatBar();
        var chat = view == "nomi";
        if (chat != chatShown)
        {
            chatShown = chat;
            FrameworkElement show = chat ? ChatBar : CommandButton;
            FrameworkElement hide = chat ? CommandButton : ChatBar;
            var focused = Root.XamlRoot is { } root && FocusManager.GetFocusedElement(root) is DependencyObject current && Within(current, hide);
            show.Visibility = Visibility.Visible;
            Morph(show, hide, 24);
            hide.Visibility = Visibility.Collapsed;
            if (focused) (chat ? (Control)ChatBox : CommandButton).Focus(FocusState.Keyboard);
        }
        RefreshChatBar();
    }

    private static bool Within(DependencyObject element, DependencyObject container)
    {
        for (var node = element; node is not null; node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(node))
            if (node == container) return true;
        return false;
    }

    private void BuildChatBar()
    {
        chatAttach = RowTool("\uE723", T("nomiAttach"), "NomiAttach");
        chatAttach.Click += async (_, _) => await AttachNomiDocuments();
        ChatAttachSlot.Content = chatAttach;
        chatSend = new Button
        {
            Style = (Style)Application.Current.Resources["NomiPrimary"],
            Width = 36, Height = 36, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0),
            CornerRadius = new CornerRadius(18)
        };
        chatSend.Click += async (_, _) => await SubmitChat();
        ChatSendSlot.Content = chatSend;
        ChatBar.SizeChanged += (_, _) => { if (nomiList is not null) nomiList.Padding = new Thickness(0, 0, 0, ThreadClearance); };
    }

    private void RefreshChatBar()
    {
        if (chatSend is null || chatAttach is null) return;
        var running = nomiRun is not null;
        AutomationProperties.SetName(chatAttach, T("nomiAttach"));
        ToolTipService.SetToolTip(chatAttach, T("nomiAttach"));
        chatAttach.IsEnabled = !running && !(nomiNoModel && openThread is null);
        var label = running ? T("stop") : T("chatSend");
        chatSend.Content = new FontIcon { Glyph = running ? "\uE71A" : "\uE724", FontSize = 14 };
        AutomationProperties.SetName(chatSend, label);
        ToolTipService.SetToolTip(chatSend, label);
        AutomationProperties.SetAutomationId(chatSend, running ? "NomiStop" : "ChatSend");
        chatSend.IsEnabled = running || ChatBox.Text.Trim().Length > 0;
    }

    private async Task SubmitChat()
    {
        if (nomiRun is not null)
        {
            nomiRun.Cancel();
            return;
        }
        var text = ChatBox.Text.Trim();
        if (text.Length == 0) return;
        if (inference.Ready || inference.HasModel) ChatBox.Text = "";
        await SendNomi(text);
    }

    private void ChatBoxChanged(object sender, TextChangedEventArgs args) => RefreshChatBar();

    private async void ChatBoxKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Enter && !InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down))
        {
            args.Handled = true;
            if (nomiRun is null) await SubmitChat();
        }
        else if (args.Key == VirtualKey.Escape && nomiRun is not null)
        {
            args.Handled = true;
            nomiRun.Cancel();
        }
    }
}
