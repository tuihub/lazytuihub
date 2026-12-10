using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi;

internal sealed class ScaffoldParts : AvaloniaObject
{
    internal interface IShellNavigationHost
    {
        bool IsMergedMode { get; }
        void AttachSubNavigation(WorkspaceScaffold owner, Control? subNavigation);
        void DetachSubNavigation(WorkspaceScaffold owner);
        void NotifySubNavigationInvoked();
    }

    internal interface IToggleOwner
    {
        void RegisterPageToggleHost(Control page);
        void UnregisterPageToggleHost(Control page);
    }

    internal const double ProgressHeight = 2;

    internal static readonly AttachedProperty<bool> NavigationVisibleProperty = AvaloniaProperty.RegisterAttached<
        ScaffoldParts,
        Control,
        bool
    >("NavigationVisible", inherits: true);
    internal static readonly AttachedProperty<ICommand?> NavigationCommandProperty = AvaloniaProperty.RegisterAttached<
        ScaffoldParts,
        Control,
        ICommand?
    >("NavigationCommand", inherits: true);
    internal static readonly AttachedProperty<UniversalSymbol> NavigationIconProperty =
        AvaloniaProperty.RegisterAttached<ScaffoldParts, Control, UniversalSymbol>(
            "NavigationIcon",
            UniversalSymbol.SidebarLeft,
            inherits: true
        );
    internal static readonly AttachedProperty<string> NavigationLabelProperty = AvaloniaProperty.RegisterAttached<
        ScaffoldParts,
        Control,
        string
    >("NavigationLabel", "Show navigation", inherits: true);
    internal static readonly AttachedProperty<IShellNavigationHost?> ShellHostProperty =
        AvaloniaProperty.RegisterAttached<ScaffoldParts, Control, IShellNavigationHost?>("ShellHost", inherits: true);
    internal static readonly AttachedProperty<IToggleOwner?> ToggleOwnerProperty = AvaloniaProperty.RegisterAttached<
        ScaffoldParts,
        Control,
        IToggleOwner?
    >("ToggleOwner", inherits: true);
    internal static readonly AttachedProperty<bool> EmbeddedNavigationProperty = AvaloniaProperty.RegisterAttached<
        ScaffoldParts,
        Control,
        bool
    >("EmbeddedNavigation", inherits: true);
    internal static readonly AttachedProperty<ICommand?> DrawerCloseCommandProperty = AvaloniaProperty.RegisterAttached<
        ScaffoldParts,
        Control,
        ICommand?
    >("DrawerCloseCommand", inherits: true);

    internal static ContentControl Slot(AvaloniaProperty property, string styleClass) =>
        new()
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Classes = { styleClass },
            [!ContentControl.ContentProperty] = new TemplateBinding(property),
        };

    internal static ActionButton IconButton(string label, UniversalSymbol symbol)
    {
        var button = new ActionButton
        {
            Icon = symbol,
            Emphasis = ActionEmphasis.Quiet,
            Classes = { "universal-scaffold-icon-button" },
        };
        AutomationProperties.SetName(button, label);
        ToolTip.SetTip(button, label);
        return button;
    }

    internal static Control? Focused(Control owner) =>
        TopLevel.GetTopLevel(owner)?.FocusManager?.GetFocusedElement() as Control;

    internal static bool RestoreFocus(Control? previous)
    {
        if (previous is not { IsEffectivelyVisible: true, IsEffectivelyEnabled: true })
            return false;
        previous.BringIntoView();
        return previous.Focus();
    }

    internal static void FocusFirst(Control surface)
    {
        var candidates = surface
            .GetVisualDescendants()
            .OfType<Control>()
            .Where(control =>
                control.Focusable
                && control.IsEffectivelyEnabled
                && control.IsEffectivelyVisible
                && KeyboardNavigation.GetIsTabStop(control)
            )
            .ToArray();
        var target = candidates.FirstOrDefault(control => control is TextBox or SelectingItemsControl)
            ?? candidates.FirstOrDefault()
            ?? surface;
        target.Focus();
    }

    internal static bool IsBack(KeyEventArgs e) =>
        e.Key == Key.Escape
        || (OperatingSystem.IsMacOS() && e.Key == Key.OemOpenBrackets && e.KeyModifiers == KeyModifiers.Meta)
        || (!OperatingSystem.IsMacOS() && e.Key == Key.Left && e.KeyModifiers == KeyModifiers.Alt);

    internal sealed class Command(Action execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add
            { /* This command is always enabled and never raises state changes. */
            }
            remove
            { /* No handler is retained because CanExecute cannot change. */
            }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => execute();
    }
}
