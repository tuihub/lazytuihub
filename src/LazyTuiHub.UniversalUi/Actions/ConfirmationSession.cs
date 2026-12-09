using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi;

internal sealed class ConfirmationSession
{
    private readonly Window owner;
    private readonly Confirmation request;
    private readonly Grid overlay;
    private readonly Border modalSurface;
    private readonly ActionButton confirm;
    private readonly ActionButton cancel;
    private readonly TaskCompletionSource<bool> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private ContentPresenter? contentPresenter;

    private ConfirmationSession(Window owner, Confirmation request)
    {
        this.owner = owner;
        this.request = request;
        confirm = CreateAction("PART_ConfirmButton", request.ConfirmText);
        confirm.Role = request.Role;
        confirm.IsDefault = request.DefaultButton == ConfirmationButton.Confirm;
        cancel = CreateAction("PART_CancelButton", request.CancelText);
        cancel.IsDefault = request.DefaultButton == ConfirmationButton.Cancel;
        cancel.IsCancel = true;
        if (OperatingSystem.IsMacOS())
            cancel.HotKey = new KeyGesture(Key.OemPeriod, KeyModifiers.Meta);
        confirm.Click += (_, _) => completion.TrySetResult(true);
        cancel.Click += (_, _) => completion.TrySetResult(false);
        modalSurface = CreateSurface();
        overlay = CreateOverlay();
    }

    internal static Task<bool> ShowAsync(Window owner, Confirmation request, CancellationToken cancellationToken) =>
        new ConfirmationSession(owner, request).RunAsync(cancellationToken);

    private async Task<bool> RunAsync(CancellationToken cancellationToken)
    {
        owner.ApplyTemplate();
        owner.UpdateLayout();
        var presenter = owner.Presenter
            ?? throw new InvalidOperationException("Confirmation needs a Window template with a content presenter.");
        var layer = OverlayLayer.GetOverlayLayer(presenter)
            ?? throw new InvalidOperationException("Confirmation needs the Window template's OverlayLayer.");
        var previousFocus = owner.FocusManager?.GetFocusedElement() as Control;
        var scope = ConfirmationOwnerScope.For(owner);
        owner.Closed += OwnerClosed;
        owner.PropertyChanged += OwnerChanged;
        overlay.Loaded += SurfaceLoaded;
        await using var registration = cancellationToken.Register(() =>
            Dispatcher.UIThread.Post(() => completion.TrySetCanceled(cancellationToken))
        );
        scope.Push(overlay, presenter, previousFocus);
        try
        {
            layer.Children.Add(overlay);
            return await completion.Task;
        }
        finally
        {
            owner.Closed -= OwnerClosed;
            owner.PropertyChanged -= OwnerChanged;
            overlay.Loaded -= SurfaceLoaded;
            layer.Children.Remove(overlay);
            contentPresenter?.SetCurrentValue(ContentPresenter.ContentProperty, null);
            var restoreFocus = scope.Remove(overlay, previousFocus);
            if (
                owner.IsVisible
                && restoreFocus is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true }
                && TopLevel.GetTopLevel(restoreFocus) == owner
            )
                restoreFocus.Focus();
        }
    }

    private Border CreateSurface()
    {
        var title = new TextBlock
        {
            Name = "PART_ConfirmationTitle",
            Text = request.Title,
            TextWrapping = TextWrapping.Wrap,
            Classes = { "universal-confirmation-title", "page-title" },
        };
        var content = new ContentPresenter
        {
            Content =
                (request.Content ?? request.Message) is string text && request.ContentTemplate is null
                    ? new TextBlock
                    {
                        Text = text,
                        TextWrapping = TextWrapping.Wrap,
                        Classes = { "universal-confirmation-message" },
                    }
                    : request.Content ?? request.Message,
            ContentTemplate = request.ContentTemplate,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        contentPresenter = content;
        var actions = CreateActions();
        var footer = new Border { Classes = { "universal-confirmation-footer" }, Child = actions };
        DockPanel.SetDock(footer, Dock.Bottom);
        var surface = new Border
        {
            Name = "PART_ConfirmationSurface",
            Focusable = true,
            IsTabStop = false,
            Classes = { "universal-confirmation-surface" },
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new DockPanel
            {
                Children =
                {
                    footer,
                    new ScrollViewer
                    {
                        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                        Content = new StackPanel
                        {
                            Classes = { "universal-confirmation-body" },
                            Children = { title, content },
                        },
                    },
                },
            },
        };
        AutomationProperties.SetControlTypeOverride(surface, AutomationControlType.Window);
        AutomationProperties.SetName(surface, request.Title);
        if ((request.Content ?? request.Message) is string message)
            AutomationProperties.SetHelpText(surface, message);
        return surface;
    }

    private Grid CreateOverlay()
    {
        var result = new Grid
        {
            Name = "PART_ConfirmationOverlay",
            Classes = { "universal-confirmation-overlay" },
            Children = { modalSurface },
        };
        result.Bind(StyledElement.DataContextProperty, new Binding(nameof(owner.DataContext)) { Source = owner });
        result.Bind(Layoutable.WidthProperty, new Binding("ClientSize.Width") { Source = owner });
        result.Bind(Layoutable.HeightProperty, new Binding("ClientSize.Height") { Source = owner });
        KeyboardNavigation.SetTabNavigation(result, KeyboardNavigationMode.Cycle);
        return result;
    }

    private Panel CreateActions()
    {
        var first = Resource<bool>("AffirmativeFirst") ? confirm : cancel;
        var second = first == confirm ? cancel : confirm;
        Panel actions;
        if (Resource<bool>("VerticalActions"))
            actions = new StackPanel { Classes = { "universal-confirmation-actions" } };
        else if (Resource<bool>("EqualActions"))
        {
            actions = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,*"),
                Classes = { "universal-confirmation-actions" },
            };
            Grid.SetColumn(second, 1);
        }
        else
            actions = new WrapPanel
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                Classes = { "universal-confirmation-actions" },
            };
        actions.Children.Add(first);
        actions.Children.Add(second);
        if (UniversalStyles.GetDesign(owner) == UniversalDesign.Material)
        {
            confirm.Emphasis = ActionEmphasis.Quiet;
            cancel.Emphasis = ActionEmphasis.Quiet;
        }
        else
        {
            confirm.Emphasis = ActionEmphasis.Prominent;
            cancel.Emphasis = ActionEmphasis.Standard;
        }
        return actions;
    }

    private T Resource<T>(string suffix) =>
        owner.TryFindResource($"UniversalUi.Confirmation.{suffix}", out var value) && value is T typed
            ? typed
            : throw new InvalidOperationException($"UniversalStyles is missing UniversalUi.Confirmation.{suffix}.");

    private static ActionButton CreateAction(string name, string text)
    {
        var action = new ActionButton
        {
            Name = name,
            Content = new TextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
            },
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Classes = { "universal-confirmation-action" },
        };
        AutomationProperties.SetName(action, text);
        return action;
    }

    private void SurfaceLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs args)
    {
        if (completion.Task.IsCompleted || !ConfirmationOwnerScope.For(owner).IsTop(overlay))
            return;
        var requested = request.InitialFocus;
        if (requested is not null && requested.GetVisualAncestors().Contains(overlay) && requested.Focus())
            return;
        if (request.InitialButton == ConfirmationButton.Confirm)
            confirm.Focus();
        else if (request.InitialButton == ConfirmationButton.Cancel)
            cancel.Focus();
        else
            modalSurface.Focus();
    }

    private void OwnerClosed(object? sender, EventArgs args) => completion.TrySetResult(false);

    private void OwnerChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.Property == Visual.IsVisibleProperty && !owner.IsVisible)
            completion.TrySetResult(false);
    }
}
