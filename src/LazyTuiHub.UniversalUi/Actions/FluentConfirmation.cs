using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;

namespace LazyTuiHub.UniversalUi;

internal static class FluentConfirmation
{
    internal static async Task<bool> ShowAsync(Window owner, Confirmation request, CancellationToken cancellationToken)
    {
        var dialog = new FAContentDialog
        {
            Title = request.Title,
            Content = request.Content ?? request.Message,
            ContentTemplate = request.ContentTemplate,
            DataContext = request.DataContext ?? owner.DataContext,
            PrimaryButtonText = request.ConfirmText,
            CloseButtonText = request.CancelText,
            DefaultButton = request.DefaultButton switch
            {
                ConfirmationButton.Confirm => FAContentDialogButton.Primary,
                ConfirmationButton.Cancel => FAContentDialogButton.Close,
                _ => FAContentDialogButton.None,
            },
            Focusable = true,
        };
        owner.ApplyTemplate();
        var presenter = owner.Presenter
            ?? throw new InvalidOperationException("Confirmation requires the Window's content presenter.");
        var previousFocus = owner.FocusManager?.GetFocusedElement() as Control;
        var scope = ConfirmationOwnerScope.For(owner);
        dialog.Opened += Opened;
        dialog.AddHandler(InputElement.KeyDownEvent, CancelKey, RoutingStrategies.Tunnel);
        owner.Closed += OwnerClosed;
        owner.PropertyChanged += OwnerChanged;
        await using var registration = cancellationToken.Register(() => Dispatcher.UIThread.Post(dialog.Hide));
        scope.Push(dialog, presenter, previousFocus);
        try
        {
            var result = await dialog.ShowAsync(owner);
            cancellationToken.ThrowIfCancellationRequested();
            return result == FAContentDialogResult.Primary;
        }
        finally
        {
            owner.Closed -= OwnerClosed;
            owner.PropertyChanged -= OwnerChanged;
            dialog.Content = null;
            var restore = scope.Remove(dialog, previousFocus);
            if (
                owner.IsVisible
                && restore is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true }
                && TopLevel.GetTopLevel(restore) == owner
            )
                restore.Focus();
        }

        void Opened(object? sender, EventArgs e)
        {
            var actions = dialog.GetVisualDescendants().OfType<Button>().ToArray();
            var confirm = actions.Single(button =>
                string.Equals(button.Name, "PrimaryButton", StringComparison.Ordinal)
            );
            var cancel = actions.Single(button => string.Equals(button.Name, "CloseButton", StringComparison.Ordinal));
            AutomationProperties.SetAutomationId(confirm, "PART_ConfirmButton");
            AutomationProperties.SetAutomationId(cancel, "PART_CancelButton");
            AutomationProperties.SetName(confirm, request.ConfirmText);
            AutomationProperties.SetName(cancel, request.CancelText);
            confirm.IsDefault = request.DefaultButton == ConfirmationButton.Confirm;
            cancel.IsDefault = request.DefaultButton == ConfirmationButton.Cancel;
            cancel.IsCancel = true;
            if (request.Role == ActionRole.Destructive)
                confirm.Classes.Add("universal-destructive");
            if (request.InitialFocus is { } initial && initial.GetVisualAncestors().Contains(dialog) && initial.Focus())
                return;
            if (request.InitialButton == ConfirmationButton.Confirm)
                confirm.Focus();
            else if (request.InitialButton == ConfirmationButton.Cancel)
                cancel.Focus();
            else
                dialog.Focus();
        }

        void CancelKey(object? sender, KeyEventArgs e)
        {
            if (
                e.Key == Key.Escape
                || (OperatingSystem.IsMacOS() && e.Key == Key.OemPeriod && e.KeyModifiers == KeyModifiers.Meta)
            )
            {
                dialog.Hide();
                e.Handled = true;
            }
        }
        void OwnerClosed(object? sender, EventArgs e) => dialog.Hide();
        void OwnerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == Visual.IsVisibleProperty && !owner.IsVisible)
                dialog.Hide();
        }
    }
}
