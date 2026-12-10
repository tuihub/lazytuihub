using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi;

public sealed partial class WorkspaceScaffold
{
    private const string DefaultNavigationLabel = "Show navigation";

    private Grid? columns;
    private Border? navInlineSpacer;
    private Grid? contentColumn;
    private Border? fallbackNavBar;
    private ActionButton? fallbackNavButton;
    private ContentControl? contentHost;
    private ContentControl? inspectorHost;
    private Border? inspectorPane;
    private Border? backBar;
    private ActionButton? backNavButton;
    private ActionButton? backButton;
    private ContentControl? navigationHost;
    private Grid? navigationLayer;
    private Border? navigationSurface;
    private Border? navigationScrim;
    private Grid? drawerLayer;
    private Border? drawerSurface;
    private Border? drawerScrim;

    private Grid BuildTemplate()
    {
        contentColumn = BuildContentColumn();
        inspectorPane = BuildInspectorPane();
        navigationLayer = BuildNavigationLayer();
        drawerLayer = BuildDrawerLayer();

        navInlineSpacer = new Border { Width = 0, IsHitTestVisible = false };
        columns = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ClipToBounds = true,
            Children = { navInlineSpacer, contentColumn, inspectorPane, navigationLayer, drawerLayer },
        };
        return columns;
    }

    private Grid BuildContentColumn()
    {
        fallbackNavButton = ScaffoldParts.IconButton(DefaultNavigationLabel, UniversalSymbol.SidebarLeft);
        fallbackNavButton.Click += (_, _) => SetCurrentValue(IsSubNavigationDrawerOpenProperty, true);
        fallbackNavBar = new Border
        {
            Classes = { "universal-workspace-nav-bar" },
            IsVisible = false,
            Child = fallbackNavButton,
        };
        contentHost = ScaffoldParts.Slot(ContentProperty, "universal-workspace-content");
        Grid.SetRow(contentHost, 1);
        var column = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            Children = { fallbackNavBar, contentHost },
        };
        Grid.SetColumn(column, 1);
        return column;
    }

    private Border BuildInspectorPane()
    {
        inspectorHost = ScaffoldParts.Slot(InspectorProperty, "universal-workspace-inspector-content");
        Grid.SetRow(inspectorHost, 1);
        backNavButton = ScaffoldParts.IconButton(DefaultNavigationLabel, UniversalSymbol.SidebarLeft);
        backNavButton.IsVisible = false;
        backButton = new ActionButton
        {
            Icon = UniversalSymbol.Back,
            Emphasis = ActionEmphasis.Quiet,
            [!ContentControl.ContentProperty] = new TemplateBinding(BackLabelProperty),
            Classes = { "universal-scaffold-back" },
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        backButton.Click += (_, _) => SetCurrentValue(IsInspectorOpenProperty, false);
        const double backBarSpacing = 6;
        backBar = new Border
        {
            Classes = { "universal-workspace-back-bar" },
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = backBarSpacing,
                Children = { backNavButton, backButton },
            },
        };
        var pane = new Border
        {
            Classes = { "universal-workspace-inspector" },
            ClipToBounds = true,
            Child = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { backBar, inspectorHost } },
        };
        Grid.SetColumn(pane, InspectorColumn);
        return pane;
    }

    private Grid BuildNavigationLayer()
    {
        navigationHost = new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Classes = { "universal-workspace-navigation-content" },
        };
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
        navigationScrim = new Border
        {
            Classes = { "universal-scaffold-scrim" },
            IsVisible = false,
            Opacity = 0,
        };
        navigationScrim.PointerPressed += (_, e) =>
        {
            CloseNavigation();
            e.Handled = true;
        };
        return new Grid { ClipToBounds = true, Children = { navigationScrim, navigationSurface } };
    }

    private Grid BuildDrawerLayer()
    {
        drawerSurface = new Border
        {
            Classes = { "universal-workspace-drawer" },
            HorizontalAlignment = HorizontalAlignment.Right,
            Child = ScaffoldParts.Slot(DrawerProperty, "universal-workspace-drawer-content"),
        };
        drawerScrim = new Border { Classes = { "universal-scaffold-scrim" }, Opacity = 0 };
        drawerScrim.PointerPressed += (_, e) =>
        {
            RequestCloseDrawer();
            e.Handled = true;
        };
        var layer = new Grid { IsVisible = false, Children = { drawerScrim, drawerSurface } };
        Grid.SetColumnSpan(layer, WorkspaceColumns);
        return layer;
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        ScaffoldOverlaySession.End(ref navigationScope);
        ScaffoldOverlaySession.End(ref drawerScope);
        base.OnApplyTemplate(e);
        SetValue(ScaffoldParts.DrawerCloseCommandProperty, new ScaffoldParts.Command(RequestCloseDrawer));
        SyncShellNavigationHost();
        UpdateLayoutState(animate: false);
    }

    private void SyncBackBarNavigationButton()
    {
        if (backNavButton is null || backBar is null)
            return;
        if (mergedToShell)
        {
            backNavButton.IsVisible = GetValue(ScaffoldParts.NavigationVisibleProperty);
            backNavButton.Command = GetValue(ScaffoldParts.NavigationCommandProperty);
            backNavButton.Icon = GetValue(ScaffoldParts.NavigationIconProperty);
            var label = GetValue(ScaffoldParts.NavigationLabelProperty);
            AutomationProperties.SetName(backNavButton, label);
            ToolTip.SetTip(backNavButton, label);
        }
        else
        {
            backNavButton.IsVisible = SubNavigation is not null;
            backNavButton.Command = openSubNavigationCommand;
            backNavButton.Icon = UniversalSymbol.SidebarLeft;
            AutomationProperties.SetName(backNavButton, DefaultNavigationLabel);
            ToolTip.SetTip(backNavButton, DefaultNavigationLabel);
        }
    }
}
