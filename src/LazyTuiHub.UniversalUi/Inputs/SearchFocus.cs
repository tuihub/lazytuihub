using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace LazyTuiHub.UniversalUi;

/// <summary>Opt-in host search shortcut for a visible TextBox, following the operating system's command modifier.</summary>
public sealed class SearchFocus : AvaloniaObject
{
    public static readonly AttachedProperty<bool> IsTargetProperty = AvaloniaProperty.RegisterAttached<
        SearchFocus,
        TextBox,
        bool
    >("IsTarget");
    private static readonly AttachedProperty<Registration?> RegistrationProperty = AvaloniaProperty.RegisterAttached<
        SearchFocus,
        TextBox,
        Registration?
    >("Registration");

    static SearchFocus() =>
        IsTargetProperty.Changed.AddClassHandler<TextBox>(
            (owner, change) =>
            {
                owner.GetValue(RegistrationProperty)?.Dispose();
                owner.SetValue(RegistrationProperty, change.GetNewValue<bool>() ? new Registration(owner) : null);
            }
        );

    public static bool GetIsTarget(TextBox owner) => owner.GetValue(IsTargetProperty);

    public static void SetIsTarget(TextBox owner, bool value) => owner.SetValue(IsTargetProperty, value);

    private sealed class Registration : IDisposable
    {
        private readonly TextBox owner;
        private TopLevel? host;

        internal Registration(TextBox owner)
        {
            this.owner = owner;
            owner.AttachedToVisualTree += Attached;
            owner.DetachedFromVisualTree += Detached;
            Attach();
        }

        public void Dispose()
        {
            owner.AttachedToVisualTree -= Attached;
            owner.DetachedFromVisualTree -= Detached;
            Detach();
        }

        private void Attached(object? sender, VisualTreeAttachmentEventArgs args) => Attach();

        private void Detached(object? sender, VisualTreeAttachmentEventArgs args) => Detach();

        private void Attach()
        {
            Detach();
            host = TopLevel.GetTopLevel(owner);
            host?.AddHandler(InputElement.KeyDownEvent, Search, RoutingStrategies.Tunnel);
        }

        private void Detach()
        {
            host?.RemoveHandler(InputElement.KeyDownEvent, Search);
            host = null;
        }

        private void Search(object? sender, KeyEventArgs e)
        {
            if (
                e.Handled
                || e.Key != Key.F
                || !owner.IsEffectivelyVisible
                || !owner.IsEffectivelyEnabled
                || e.KeyModifiers != Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers
            )
                return;
            if (owner.Focus())
            {
                owner.SelectAll();
                e.Handled = true;
            }
        }
    }
}
