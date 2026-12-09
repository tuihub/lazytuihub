using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using AvaloniaUniversal.Sdk;

namespace AvaloniaUniversal.Host.Designs;

internal static class MaterialDialog
{
    internal static async Task<bool> ShowAsync(Window owner, ConfirmationRequest request)
    {
        var content = (Control)owner.Content!;
        var layer = OverlayLayer.GetOverlayLayer(content)
            ?? throw new InvalidOperationException("The Material confirmation needs the window overlay layer.");
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancel = Action(owner, "CancelDeletion", request.CancelText);
        var confirm = Action(owner, "ConfirmDeletion", request.ConfirmText);
        cancel.Click += (_, _) => completion.TrySetResult(false);
        confirm.Click += (_, _) => completion.TrySetResult(true);

        var title = new TextBlock
        {
            Name = "AlertTitle",
            Text = request.Title,
            TextWrapping = TextWrapping.Wrap,
        };
        title.Classes.Add("HeadlineSmall");
        title.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension("OnSurface"));
        var message = new TextBlock
        {
            Name = "AlertMessage",
            Text = request.Message,
            TextWrapping = TextWrapping.Wrap,
        };
        message.Classes.Add("BodyMedium");
        message.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension("OnSurfaceVariant"));
        var actions = new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            ItemSpacing = 8,
            LineSpacing = 8,
            Margin = new Thickness(0, 24, 0, 0),
            Children = { cancel, confirm },
        };
        DockPanel.SetDock(actions, Dock.Bottom);
        var surface = new Border
        {
            Name = "MaterialConfirmationSurface",
            MaxWidth = 560,
            Margin = new Thickness(24),
            Padding = new Thickness(24),
            CornerRadius = new CornerRadius(28),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new DockPanel
            {
                Children =
                {
                    actions,
                    new ScrollViewer
                    {
                        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                        Content = new StackPanel { Spacing = 16, Children = { title, message } },
                    },
                },
            },
        };
        surface.Bind(Border.BackgroundProperty, new DynamicResourceExtension("SurfaceContainerHigh"));
        AutomationProperties.SetControlTypeOverride(surface, AutomationControlType.Window);
        AutomationProperties.SetName(surface, request.Title);
        AutomationProperties.SetHelpText(surface, request.Message);
        var overlay = new Grid
        {
            Name = "DeletionConfirmation",
            Background = new SolidColorBrush(Color.FromArgb(82, 0, 0, 0)),
            Children = { surface },
        };
        KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle);
        void Resize(object? sender, SizeChangedEventArgs args) => SetSize();
        void SetSize()
        {
            overlay.Width = owner.ClientSize.Width;
            overlay.Height = owner.ClientSize.Height;
            surface.MaxHeight = Math.Max(0, owner.ClientSize.Height - 48);
        }
        void CancelOnClose(object? sender, EventArgs args) => completion.TrySetResult(false);
        void OnKeyDown(object? sender, KeyEventArgs args)
        {
            if (args.Key == Key.Escape)
            {
                args.Handled = true;
                completion.TrySetResult(false);
            }
        }
        using var cancelAlias = HostInteraction.RegisterCancel(overlay, () => completion.TrySetResult(false));
        var wasEnabled = content.IsEnabled;
        content.SetCurrentValue(InputElement.IsEnabledProperty, false);
        SetSize();
        layer.Children.Add(overlay);
        owner.SizeChanged += Resize;
        owner.Closed += CancelOnClose;
        overlay.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        DialogWindow.Current = owner;
        Dispatcher.UIThread.Post(() => cancel.Focus(), DispatcherPriority.Input);
        try
        {
            return await completion.Task;
        }
        finally
        {
            owner.SizeChanged -= Resize;
            owner.Closed -= CancelOnClose;
            overlay.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
            layer.Children.Remove(overlay);
            content.SetCurrentValue(InputElement.IsEnabledProperty, wasEnabled);
            DialogWindow.Current = null;
        }
    }

    private static Button Action(Window owner, string id, string label)
    {
        var button = new Button
        {
            Name = id,
            Theme = (ControlTheme)owner.FindResource("M3TextButton")!,
            IsDefault = false,
            MinHeight = 48,
            FontSize = 14,
            Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap },
        };
        AutomationProperties.SetName(button, label);
        return button;
    }
}
