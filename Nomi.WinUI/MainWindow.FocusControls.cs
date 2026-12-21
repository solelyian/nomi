using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;

namespace Nomi;

public sealed partial class MainWindow
{
    private StackPanel CallControls()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        callMicButton = RoundButton(callMic ? "\uE720" : "\uEC54", T("callMic"), callMic, "Ctrl+M", "CallMic", () => _ = ToggleMic());
        row.Children.Add(callMicButton);
        var change = RoundButton("\uE7F4", T("callChange"), null, null, "CallChange", null);
        change.Flyout = WindowMenu();
        row.Children.Add(change);
        row.Children.Add(RoundButton("\uE711", T("callHang"), null, "Ctrl+Shift+H", "CallHang", EndCall, end: true));
        return row;
    }

    private List<Button> CallTools()
    {
        var paused = focusState == "paused";
        var options = HeadTool(T("callOptions"), "CallOptionsOpen", ModeSelector("Call", true), 420);
        options.Content = new FontIcon { Glyph = "", FontSize = 14 };
        options.Padding = new Thickness(8, 6, 8, 6);
        ToolTipService.SetToolTip(options, T("callOptions"));
        return
        [
            HeadAction(callVoice ? "" : "", T("callVoice"), callVoice, "Ctrl+Shift+V", "CallVoice", ToggleVoice),
            HeadAction(paused ? "" : "", T(paused ? "callResume" : "callPause"), null, "Ctrl+Shift+P", "CallPause", () => PauseFocus(!paused)),
            HeadAction("", T("callMini"), null, "Ctrl+Shift+F", "CallMiniOpen", OpenMini),
            options
        ];
    }

    private Button HeadAction(string glyph, string label, bool? on, string? keys, string automation, Action click)
    {
        var button = Chip("", "NomiGhost", null, automation);
        button.Content = new FontIcon { Glyph = glyph, FontSize = 14 };
        button.Padding = new Thickness(8, 6, 8, 6);
        button.Foreground = Palette(on == false ? "NomiInk3" : "NomiInk2");
        Describe(button, label, on, keys);
        button.Click += (_, _) => click();
        return button;
    }

    private Button? callMicButton;

    private Button RoundButton(string glyph, string label, bool? on, string? keys, string automation, Action? click, bool end = false)
    {
        var background = Palette(end ? "NomiHang" : on == false ? "NomiSurface2" : "NomiSurface");
        var ink = end && !HighContrast ? new SolidColorBrush(Microsoft.UI.Colors.White) : Palette(end ? "NomiAccentInk" : on == false ? "NomiInk3" : "NomiInk");
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 16 },
            Width = 44, Height = 44, Padding = new Thickness(0), CornerRadius = new CornerRadius(22),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            BorderThickness = new Thickness(1), BorderBrush = end ? new SolidColorBrush(Microsoft.UI.Colors.Transparent) : Palette("NomiLineStrong"),
            Background = background, Foreground = ink
        };
        if (end)
        {
            foreach (var state in new[] { "PointerOver", "Pressed" })
            {
                button.Resources[$"ButtonBackground{state}"] = background;
                button.Resources[$"ButtonForeground{state}"] = ink;
            }
        }
        Describe(button, label, on, keys);
        AutomationProperties.SetAutomationId(button, automation);
        if (click is not null) button.Click += (_, _) => click();
        Springy(button, 1.06f);
        return button;
    }

    private void Describe(Button button, string label, bool? on, string? keys)
    {
        AutomationProperties.SetName(button, on is null ? label : $"{label}, {T(on.Value ? "callOn" : "callOff")}");
        ToolTipService.SetToolTip(button, keys is null ? label : $"{label} · {keys}");
        if (keys is not null) AutomationProperties.SetAcceleratorKey(button, keys);
    }

    private MenuFlyout WindowMenu()
    {
        var menu = new MenuFlyout();
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            focusChoices = WindowCapture.List(WindowNative.GetWindowHandle(this));
            foreach (var choice in focusChoices.Take(12).Append(WholeScreen))
            {
                var item = new MenuFlyoutItem { Text = WindowName(choice) };
                item.Click += (_, _) => ChangeWindow(choice);
                menu.Items.Add(item);
            }
        };
        menu.Items.Add(new MenuFlyoutItem { Text = T("callWholeScreen") });
        return menu;
    }
}
