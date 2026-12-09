using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace LazyTuiHub.UniversalUi;

internal sealed class ScaffoldContext : AvaloniaObject
{
    internal static readonly AttachedProperty<bool> NavigationVisibleProperty = AvaloniaProperty.RegisterAttached<
        ScaffoldContext,
        Control,
        bool
    >("NavigationVisible", inherits: true);
    internal static readonly AttachedProperty<ICommand?> NavigationCommandProperty = AvaloniaProperty.RegisterAttached<
        ScaffoldContext,
        Control,
        ICommand?
    >("NavigationCommand", inherits: true);
    internal static readonly AttachedProperty<ICommand?> DrawerCloseCommandProperty = AvaloniaProperty.RegisterAttached<
        ScaffoldContext,
        Control,
        ICommand?
    >("DrawerCloseCommand", inherits: true);
}
