using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi;

public sealed partial class WorkspaceScaffold
{
    private const int InspectorColumn = 2;
    private const int WorkspaceColumns = 3;
    private const double MediumDrawerWidth = 400;
    private const double ExpandedDrawerWidth = 420;
    private const double LargeDrawerWidth = 440;
    private ScaffoldOverlaySession? drawerScope;
    private ScaffoldOverlaySession? navigationScope;
    private Control? inspectorOrigin;
    private bool inspectorPushed;
    private WindowSizeClass? lastSizeClass;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AddHandler(KeyDownEvent, NavigateBack, RoutingStrategies.Bubble);
        AddHandler(KeyDownEvent, DrawerKeyDown, RoutingStrategies.Tunnel);
        UpdateLayoutState();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        RemoveHandler(KeyDownEvent, NavigateBack);
        RemoveHandler(KeyDownEvent, DrawerKeyDown);
        ScaffoldOverlaySession.End(ref drawerScope);
        ScaffoldOverlaySession.End(ref navigationScope);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == IsInspectorOpenProperty && change.GetNewValue<bool>())
            inspectorOrigin = ScaffoldParts.Focused(this);
        base.OnPropertyChanged(change);
        if (change.Property.OwnerType == typeof(WorkspaceScaffold) || change.Property == BoundsProperty)
            UpdateLayoutState();
        if (
            change.Property == IsInspectorOpenProperty
            && !change.GetNewValue<bool>()
            && !ScaffoldParts.RestoreFocus(inspectorOrigin)
            && contentHost is not null
        )
            ScaffoldParts.FocusFirst(contentHost);
    }

    private void UpdateLayoutState()
    {
        if (columns is null)
            return;
        if (IsDrawerOpen && IsSubNavigationDrawerOpen)
        {
            SetCurrentValue(IsSubNavigationDrawerOpenProperty, false);
            return;
        }
        var attached = TopLevel.GetTopLevel(this) is not null;
        var firstLayout = lastSizeClass is null && attached;
        if (attached)
            lastSizeClass = SizeClass;
        if (
            firstLayout
            && SizeClass == WindowSizeClass.Compact
            && CompactStartsAtNavigation
            && SubNavigation is not null
        )
            SetCurrentValue(IsSubNavigationDrawerOpenProperty, true);
        var inspection =
            Inspector is not null
            && (IsInspectorOpen || (KeepInspectorVisible && SizeClass >= WindowSizeClass.Expanded));
        var pushed = inspection && SizeClass < WindowSizeClass.Expanded;
        var inline = IsNavigationInline(inspection);
        ArrangeColumns(inspection, pushed, inline);
        ArrangeNavigation(inline);
        ArrangeDrawer();
        UpdateInspectorFocus(pushed);
    }

    private bool IsNavigationInline(bool inspection)
    {
        if (SubNavigation is null)
            return false;
        if (SizeClass == WindowSizeClass.Large)
            return !inspection || LayoutMode == WorkspaceLayoutMode.NavigatorContentInspector;
        return SizeClass == WindowSizeClass.Expanded && !inspection;
    }

    private void ArrangeColumns(bool inspection, bool pushed, bool navigationInline)
    {
        var masterWidth =
            SizeClass == WindowSizeClass.Expanded && double.IsFinite(ExpandedContentMasterWidth)
                ? ExpandedContentMasterWidth
                : ContentMasterWidth;
        var fixedMaster = !pushed && inspection && double.IsFinite(masterWidth);
        columns!.ColumnDefinitions[0].Width = new GridLength(navigationInline ? SubNavigationWidth : 0);
        columns.ColumnDefinitions[1].Width = fixedMaster ? new GridLength(masterWidth) : GridLength.Star;
        var inspectorWidth = new GridLength(0);
        if (inspection && !pushed)
            inspectorWidth = fixedMaster ? GridLength.Star : InspectorWidth;
        columns.ColumnDefinitions[InspectorColumn].Width = inspectorWidth;
        contentHost!.IsVisible = !pushed;
        inspectorPane!.IsVisible = inspection;
        Grid.SetColumn(inspectorPane, pushed ? 1 : InspectorColumn);
        backBar!.IsVisible = pushed;
    }

    private void ArrangeNavigation(bool inline)
    {
        var overlay = SubNavigation is not null && !inline && IsSubNavigationDrawerOpen;
        navigationLayer!.IsVisible = inline || overlay;
        Grid.SetColumnSpan(navigationLayer, overlay ? WorkspaceColumns : 1);
        const double compactScrimMargin = 48;
        const double maxCompactNavigationWidth = 320;
        var overlayWidth =
            SizeClass == WindowSizeClass.Compact
                ? Math.Min(Math.Max(Bounds.Width - compactScrimMargin, SubNavigationWidth), maxCompactNavigationWidth)
                : SubNavigationWidth;
        navigationSurface!.Width = overlay ? Math.Min(Bounds.Width, overlayWidth) : SubNavigationWidth;
        navigationScrim!.IsVisible = overlay;
        contentHost!.SetValue(ScaffoldParts.NavigationVisibleProperty, SubNavigation is not null && !inline);
        ScaffoldOverlaySession.Update(ref navigationScope, overlay, navigationLayer, navigationSurface, direction: -1);
    }

    private void ArrangeDrawer()
    {
        var open = Drawer is not null && IsDrawerOpen;
        drawerLayer!.IsVisible = open;
        var width = SizeClass switch
        {
            WindowSizeClass.Compact => Bounds.Width,
            WindowSizeClass.Medium => MediumDrawerWidth,
            WindowSizeClass.Expanded => ExpandedDrawerWidth,
            _ => LargeDrawerWidth,
        };
        drawerSurface!.Width = Math.Min(Bounds.Width, width);
        ScaffoldOverlaySession.Update(ref drawerScope, open, drawerLayer, drawerSurface);
    }

    private void UpdateInspectorFocus(bool pushed)
    {
        if (pushed == inspectorPushed)
            return;
        inspectorPushed = pushed;
        if (!pushed)
            return;
        inspectorOrigin ??= ScaffoldParts.Focused(this);
        Dispatcher.UIThread.Post(
            () =>
            {
                if (inspectorPushed && inspectorHost is not null)
                    ScaffoldParts.FocusFirst(inspectorHost);
            },
            DispatcherPriority.Loaded
        );
    }

    private void RequestCloseDrawer()
    {
        if (IsDrawerBusy)
            return;
        if (CloseDrawerCommand is { } command)
        {
            if (command.CanExecute(null))
                command.Execute(null);
        }
        else
            SetCurrentValue(IsDrawerOpenProperty, false);
    }

    private void CloseNavigation() => SetCurrentValue(IsSubNavigationDrawerOpenProperty, false);

    private void NavigationReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Source is Visual source && source.GetSelfAndVisualAncestors().OfType<ListBoxItem>().Any())
            CloseNavigation();
    }

    private void NavigateBack(object? sender, KeyEventArgs e)
    {
        if (!ScaffoldParts.IsBack(e) || TextInputComposition.IsComposing(ScaffoldParts.Focused(this)))
            return;
        if (IsDrawerOpen)
            return;
        if (IsSubNavigationDrawerOpen)
            CloseNavigation();
        else if (inspectorPushed)
            SetCurrentValue(IsInspectorOpenProperty, false);
        else if (CompactStartsAtNavigation && SizeClass == WindowSizeClass.Compact && SubNavigation is not null)
            SetCurrentValue(IsSubNavigationDrawerOpenProperty, true);
        else
            return;
        e.Handled = true;
    }

    private void DrawerKeyDown(object? sender, KeyEventArgs e)
    {
        if (
            IsDrawerOpen
            && (
                e.Key == Key.Escape
                || (OperatingSystem.IsMacOS() && e.Key == Key.OemPeriod && e.KeyModifiers == KeyModifiers.Meta)
            )
        )
        {
            if (TextInputComposition.IsComposing(ScaffoldParts.Focused(this)))
                return;
            RequestCloseDrawer();
            e.Handled = true;
        }
    }
}
