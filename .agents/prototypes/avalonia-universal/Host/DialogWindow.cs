using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using AvaloniaUniversal.Sdk;

namespace AvaloniaUniversal.Host;

internal static class DialogWindow
{
    internal static Window? Current { get; set; }

    internal static async Task<bool> ShowAsync(
        Window owner,
        ConfirmationRequest request,
        bool actionFirst = false,
        bool defaultConfirm = false,
        Action<Button, bool>? configureAction = null
    )
    {
        var cancel = new Button
        {
            Name = "CancelDeletion",
            Content = request.CancelText,
            IsCancel = true,
        };
        var confirm = new Button
        {
            Name = "ConfirmDeletion",
            Content = request.ConfirmText,
            IsDefault = defaultConfirm,
        };
        configureAction?.Invoke(cancel, false);
        configureAction?.Invoke(confirm, true);
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
        };
        actions.Children.Add(actionFirst ? confirm : cancel);
        actions.Children.Add(actionFirst ? cancel : confirm);
        var dialog = new Window
        {
            Name = "DeletionConfirmation",
            Title = request.Title,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(24),
                Spacing = 24,
                Children =
                {
                    new TextBlock { Text = request.Title, FontSize = 20 },
                    new TextBlock { Text = request.Message, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    actions,
                },
            },
        };
        KeyboardNavigation.SetTabNavigation(dialog, KeyboardNavigationMode.Cycle);
        cancel.Click += (_, _) => dialog.Close(false);
        confirm.Click += (_, _) => dialog.Close(true);
        using var cancelAlias = HostInteraction.RegisterCancel(dialog, () => dialog.Close(false));
        dialog.Opened += (_, _) => Dispatcher.UIThread.Post(() => cancel.Focus(), DispatcherPriority.Input);
        Current = dialog;
        try
        {
            return await dialog.ShowDialog<bool>(owner);
        }
        finally
        {
            Current = null;
        }
    }
}
