using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaUniversal.Sdk;

namespace AvaloniaUniversal.Host.Designs;

internal sealed class MacAlertWindow : Window
{
    private MacAlertWindow(Window owner, ConfirmationRequest request)
    {
        Name = "DeletionConfirmation";
        Title = request.Title;
        Icon = owner.Icon;
        Width = Math.Min(320, owner.ClientSize.Width - 32);
        MaxHeight = owner.ClientSize.Height - 32;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        CanMinimize = false;
        CanMaximize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        RequestedThemeVariant = owner.ActualThemeVariant;

        var cancel = Action("CancelDeletion", request.CancelText);
        cancel.IsCancel = true;
        var confirm = Action("ConfirmDeletion", request.ConfirmText);
        cancel.Click += (_, _) => Close(false);
        confirm.Click += (_, _) => Close(true);

        var text = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock
                {
                    Name = "AlertTitle",
                    Text = request.Title,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold,
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                },
                new TextBlock
                {
                    Name = "AlertMessage",
                    Text = request.Message,
                    FontSize = 11,
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        };
        var actions = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(0, 16, 0, 0),
            Children = { confirm, cancel },
        };
        DockPanel.SetDock(actions, Dock.Bottom);
        Content = new Border
        {
            Background = owner.Background,
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(20),
            Child = new DockPanel
            {
                Children =
                {
                    actions,
                    new ScrollViewer
                    {
                        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                        Content = text,
                    },
                },
            },
        };
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        Opened += (_, _) => Dispatcher.UIThread.Post(() => cancel.Focus(), DispatcherPriority.Input);
    }

    internal static async Task<bool> ShowAsync(Window owner, ConfirmationRequest request)
    {
        var dialog = new MacAlertWindow(owner, request);
        using var disabledOwner = owner.SetValue(IsEnabledProperty, false, BindingPriority.Animation);
        using var cancelAlias = HostInteraction.RegisterCancel(dialog, () => dialog.Close(false));
        DialogWindow.Current = dialog;
        try
        {
            return await dialog.ShowDialog<bool>(owner);
        }
        finally
        {
            DialogWindow.Current = null;
        }
    }

    private static Button Action(string id, string label)
    {
        var button = new Button
        {
            Name = id,
            IsDefault = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = new TextBlock
            {
                Text = label,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
            },
        };
        AutomationProperties.SetName(button, label);
        return button;
    }
}
