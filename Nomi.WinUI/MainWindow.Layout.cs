using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Nomi;

public sealed partial class MainWindow
{
    private static readonly ConditionalWeakTable<DependencyObject, object> baseSizes = new();
    private static readonly ConditionalWeakTable<DependencyObject, object> tiered = new();
    private readonly List<TextBlock> railHints = [];
    private Tier tier = Tokens.Wide;
    private bool asideOpen;
    private Button? asideToggle;
    private (string Label, bool Motion)? asideToggleKey;

    private bool AsideWanted => view is not ("nomi" or "today");

    private void WireLayout()
    {
        Sidebar.PointerEntered += (_, _) => { foreach (var hint in railHints) hint.Opacity = 0.8; };
        Sidebar.PointerExited += (_, _) => { foreach (var hint in railHints) hint.Opacity = 0; };
        Root.SizeChanged += (_, args) =>
        {
            var next = Tokens.For(args.NewSize.Width);
            if (next == tier) return;
            tier = next;
            asideOpen = false;
            historyShown = next.Name != Tokens.Compact.Name;
            Refresh();
        };
    }

    private void LayOut()
    {
        SidebarColumn.Width = new GridLength(tier.Rail);
        Sidebar.Padding = tier.RailLabels ? new Thickness(10, 14, 10, 12) : new Thickness(6, 14, 6, 10);
        WorkTitle.Visibility = Visibility.Collapsed;
        ActionsTitle.Visibility = RailNote.Visibility = tier.RailLabels ? Visibility.Visible : Visibility.Collapsed;
        Body.Padding = new Thickness(0, 0, tier.Gap, tier.Gap);
        var docked = tier.AsideDocked && AsideWanted;
        AsideColumn.Width = new GridLength(docked ? tier.Aside : 0);
        MainArea.Margin = new Thickness(tier.Gap, tier.Gap, docked ? tier.Gap : 0, 0);
        Aside.Margin = new Thickness(0, tier.Gap, 0, 0);
        Grid.SetColumn(Aside, docked ? 2 : 1);
        Aside.Width = docked ? double.NaN : tier.Aside;
        Aside.HorizontalAlignment = docked ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
        Canvas.SetZIndex(Aside, docked ? 0 : 20);
        Aside.Visibility = AsideWanted && (docked || asideOpen) ? Visibility.Visible : Visibility.Collapsed;
        AsideScrim.Visibility = !docked && asideOpen && AsideWanted ? Visibility.Visible : Visibility.Collapsed;
        LayOutAsideToggle(!docked && AsideWanted);
        ScaleText(Body);
    }

    private void LayOutAsideToggle(bool shown)
    {
        var label = T("panel");
        if (asideToggle is null || asideToggleKey != (label, motion))
        {
            var button = Chip(label, "NomiChip", "\uE8A0", "AsideToggle");
            button.Click += (_, _) => ToggleAside(button);
            AsideSlot.Children.Clear();
            AsideSlot.Children.Add(button);
            asideToggle = button;
            asideToggleKey = (label, motion);
        }
        asideToggle.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetItemStatus(asideToggle, asideOpen ? T("current") : "");
    }

    private void ToggleAside(FrameworkElement? origin)
    {
        asideOpen = !asideOpen;
        LayOut();
        if (asideOpen) Morph(Aside, origin);
    }

    private void ScaleText(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            switch (child)
            {
                case TextBlock text when !tiered.TryGetValue(text, out _): text.FontSize = Scaled(text, text.FontSize); break;
                case FontIcon icon: icon.FontSize = Scaled(icon, icon.FontSize); break;
            }
            ScaleText(child);
        }
    }

    private double Scaled(DependencyObject element, double current)
    {
        var size = (double)baseSizes.GetValue(element, _ => current);
        var ratio = size >= 24 ? tier.Title / Tokens.Wide.Title : size >= 16 ? tier.Heading / Tokens.Wide.Heading : tier.Body / Tokens.Wide.Body;
        return Math.Max(10, Math.Round(size * ratio));
    }
}
