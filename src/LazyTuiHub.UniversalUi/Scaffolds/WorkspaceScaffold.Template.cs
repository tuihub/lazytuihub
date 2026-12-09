using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi;

public sealed partial class WorkspaceScaffold
{
    private Grid? columns;
    private ContentControl? contentHost;
    private ContentControl? inspectorHost;
    private Border? inspectorPane;
    private Border? backBar;
    private ActionButton? backButton;
    private Grid? navigationLayer;
    private Border? navigationSurface;
    private Border? navigationScrim;
    private Grid? drawerLayer;
    private Border? drawerSurface;

    private Grid BuildTemplate()
    {
        contentHost = ScaffoldParts.Slot(ContentProperty, "universal-workspace-content");
        Grid.SetColumn(contentHost, 1);
        inspectorHost = ScaffoldParts.Slot(InspectorProperty, "universal-workspace-inspector-content");
        Grid.SetRow(inspectorHost, 1);
        backButton = new ActionButton
        {
            Icon = UniversalSymbol.Back,
            Emphasis = ActionEmphasis.Quiet,
            [!ContentControl.ContentProperty] = new TemplateBinding(BackLabelProperty),
            Classes = { "universal-scaffold-back" },
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        backButton.Click += (_, _) => SetCurrentValue(IsInspectorOpenProperty, false);
        backBar = new Border { Classes = { "universal-workspace-back-bar" }, Child = backButton };
        inspectorPane = new Border
        {
            Classes = { "universal-workspace-inspector" },
            Child = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { backBar, inspectorHost } },
        };
        Grid.SetColumn(inspectorPane, InspectorColumn);
        var navigationHost = ScaffoldParts.Slot(SubNavigationProperty, "universal-workspace-navigation-content");
        navigationHost.PointerReleased += NavigationReleased;
        navigationHost.KeyUp += (_, e) =>
        {
            if (
                e.Key == Key.Enter
                && e.Source is Visual source
                && source.GetSelfAndVisualAncestors().OfType<SelectingItemsControl>().Any()
            )
                CloseNavigation();
        };
        navigationSurface = new Border
        {
            Classes = { "universal-workspace-navigation" },
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = navigationHost,
        };
        navigationScrim = new Border { Classes = { "universal-scaffold-scrim" } };
        navigationScrim.PointerPressed += (_, e) =>
        {
            CloseNavigation();
            e.Handled = true;
        };
        navigationLayer = new Grid { Children = { navigationScrim, navigationSurface } };
        drawerSurface = new Border
        {
            Classes = { "universal-workspace-drawer" },
            HorizontalAlignment = HorizontalAlignment.Right,
            Child = ScaffoldParts.Slot(DrawerProperty, "universal-workspace-drawer-content"),
        };
        var drawerScrim = new Border { Classes = { "universal-scaffold-scrim" } };
        drawerScrim.PointerPressed += (_, e) =>
        {
            RequestCloseDrawer();
            e.Handled = true;
        };
        drawerLayer = new Grid { Children = { drawerScrim, drawerSurface } };
        Grid.SetColumnSpan(drawerLayer, WorkspaceColumns);
        columns = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ClipToBounds = true,
            Children = { contentHost, inspectorPane, navigationLayer, drawerLayer },
        };
        return columns;
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        ScaffoldOverlaySession.End(ref navigationScope);
        ScaffoldOverlaySession.End(ref drawerScope);
        base.OnApplyTemplate(e);
        SetValue(
            ScaffoldParts.NavigationCommandProperty,
            new ScaffoldParts.Command(() => SetCurrentValue(IsSubNavigationDrawerOpenProperty, true))
        );
        SetValue(ScaffoldParts.DrawerCloseCommandProperty, new ScaffoldParts.Command(RequestCloseDrawer));
        UpdateLayoutState();
    }
}
