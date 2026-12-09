using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi;

/// <summary>Moves focus through repeated controls, completing a directional request when its target has been arranged.</summary>
public sealed class RepeaterNavigation : AvaloniaObject
{
    public static readonly AttachedProperty<bool> IsEnabledProperty = AvaloniaProperty.RegisterAttached<
        RepeaterNavigation,
        ItemsRepeater,
        bool
    >("IsEnabled");
    private static readonly AttachedProperty<PendingFocus?> PendingProperty = AvaloniaProperty.RegisterAttached<
        RepeaterNavigation,
        ItemsRepeater,
        PendingFocus?
    >("PendingFocus");

    static RepeaterNavigation() =>
        IsEnabledProperty.Changed.AddClassHandler<ItemsRepeater>(
            (owner, change) =>
            {
                if (change.GetNewValue<bool>())
                    owner.AddHandler(InputElement.KeyDownEvent, HandleKey, RoutingStrategies.Tunnel);
                else
                {
                    owner.RemoveHandler(InputElement.KeyDownEvent, HandleKey);
                    owner.GetValue(PendingProperty)?.Dispose();
                }
            }
        );

    public static bool GetIsEnabled(ItemsRepeater owner) => owner.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(ItemsRepeater owner, bool value) => owner.SetValue(IsEnabledProperty, value);

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Reliability",
        "CA2000",
        Justification = "The repeater owns the attached request and disposes it on completion, replacement, collection changes, disablement or detachment."
    )]
    private static void HandleKey(object? sender, KeyEventArgs e)
    {
        if (sender is not ItemsRepeater owner || e.Source is not Control source || e.KeyModifiers != KeyModifiers.None)
            return;
        var item = source
            .GetVisualAncestors()
            .Prepend(source)
            .OfType<Control>()
            .FirstOrDefault(control => ReferenceEquals(control.GetVisualParent(), owner));
        if (item is null)
            return;
        var actual = owner.GetElementIndex(item);
        if (actual < 0)
            return;
        var pending = owner.GetValue(PendingProperty);
        var current = pending is not null && ReferenceEquals(pending.Origin, item) ? pending.Target : actual;
        var columns =
            owner.Layout is UniformGridLayout grid && item.Bounds.Width > 0
                ? Math.Max(
                    1,
                    (int)
                        Math.Round(
                            (owner.Bounds.Width + grid.MinColumnSpacing) / (item.Bounds.Width + grid.MinColumnSpacing)
                        )
                )
                : 1;
        var target = e.Key switch
        {
            Key.Left => current - 1,
            Key.Right => current + 1,
            Key.Up => current - columns,
            Key.Down => current + columns,
            _ => -1,
        };
        if (target < 0 || target >= (owner.ItemsSourceView?.Count ?? 0))
            return;
        pending?.Dispose();
        if (PendingFocus.TryFocusItem(owner, target))
        {
            e.Handled = true;
            return;
        }
        var request = new PendingFocus(owner, item, target);
        owner.SetValue(PendingProperty, request);
        BringTargetRowIntoView(owner, item, actual, target, columns);
        owner.UpdateLayout();
        request.CompleteIfArranged();
        e.Handled = true;
    }

    private static void BringTargetRowIntoView(ItemsRepeater owner, Control origin, int actual, int target, int columns)
    {
        var gap = owner.Layout switch
        {
            UniformGridLayout grid => grid.MinRowSpacing,
            StackLayout stack => stack.Spacing,
            _ => 0,
        };
        var bounds = origin.Bounds;
        var row = target / columns - actual / columns;
        owner.BringIntoView(new Rect(bounds.X, bounds.Y + row * (bounds.Height + gap), bounds.Width, bounds.Height));
    }

    private sealed class PendingFocus : IDisposable
    {
        private readonly ItemsRepeater owner;
        private readonly INotifyCollectionChanged? changes;

        public PendingFocus(ItemsRepeater owner, Control origin, int target)
        {
            this.owner = owner;
            Origin = origin;
            Target = target;
            changes = owner.ItemsSourceView;
            owner.LayoutUpdated += LayoutCompleted;
            owner.DetachedFromVisualTree += Detached;
            owner.PropertyChanged += OwnerChanged;
            if (changes is not null)
                changes.CollectionChanged += SourceChanged;
        }

        public Control Origin { get; }
        public int Target { get; }

        public void CompleteIfArranged()
        {
            if (!ReferenceEquals(owner.GetValue(PendingProperty), this))
                return;
            var focused = TopLevel.GetTopLevel(owner)?.FocusManager?.GetFocusedElement() as Control;
            if (
                !owner.IsEffectivelyVisible
                || !owner.IsEffectivelyEnabled
                || (focused is not null && focused != Origin && !focused.GetVisualAncestors().Contains(Origin))
            )
            {
                Dispose();
                return;
            }
            if (TryFocusItem(owner, Target))
                Dispose();
        }

        public static bool TryFocusItem(ItemsRepeater owner, int target)
        {
            foreach (var element in owner.Children.Where(control => owner.GetElementIndex(control) == target))
            {
                if (element.Bounds.Width <= 0 || element.Bounds.Height <= 0)
                    continue;
                var focus = element.Focusable
                    ? element
                    : element
                        .GetVisualDescendants()
                        .OfType<Control>()
                        .FirstOrDefault(control =>
                            control.Focusable
                            && control.IsEffectivelyVisible
                            && control.IsEffectivelyEnabled
                            && control.Bounds.Width > 0
                            && control.Bounds.Height > 0
                        );
                if (focus?.Focus(NavigationMethod.Directional) != true)
                    continue;
                element.BringIntoView();
                return true;
            }
            return false;
        }

        public void Dispose()
        {
            owner.LayoutUpdated -= LayoutCompleted;
            owner.DetachedFromVisualTree -= Detached;
            owner.PropertyChanged -= OwnerChanged;
            if (changes is not null)
                changes.CollectionChanged -= SourceChanged;
            if (ReferenceEquals(owner.GetValue(PendingProperty), this))
                owner.ClearValue(PendingProperty);
        }

        private void LayoutCompleted(object? sender, EventArgs args) => CompleteIfArranged();

        private void Detached(object? sender, VisualTreeAttachmentEventArgs args) => Dispose();

        private void SourceChanged(object? sender, NotifyCollectionChangedEventArgs args) => Dispose();

        private void OwnerChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
        {
            if (args.Property == ItemsRepeater.ItemsSourceProperty)
                Dispose();
        }
    }
}
