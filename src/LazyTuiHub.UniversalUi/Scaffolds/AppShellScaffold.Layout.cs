using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi;

public sealed partial class AppShellScaffold
{
    private const int BottomDestinationLimit = 5;
    private const int ShellRows = 3;
    private const int ShellColumns = 2;
    private const int FooterRow = 2;
    private const int AccessoryRow = 3;
    private const double FluentRailWidth = 48;
    private const double FluentPaneWidth = 244;
    private const double MaterialRailWidth = 80;
    private const double MaterialDrawerWidth = 320;
    private const double BottomBarHeight = 64;
    private const double MacLargePaneWidth = 236;
    private const double MacExpandedPaneWidth = 220;
    private const double OverlayPaneWidth = 260;

    private readonly List<MergedDestinationEntry> mergedEntries = [];
    private readonly HashSet<Control> registeredPageToggleHosts = [];
    private ScaffoldOverlaySession? navigationScope;
    private WorkspaceScaffold? hostedWorkspace;
    private Control? hostedSubNavigation;
    private WindowSizeClass? previousSizeClass;
    private SidebarLayout? appliedLayout;
    private bool? expandedPreference;
    private bool updatingSizeClass;
    private bool mergedEntriesDirty = true;
    private bool disclosureExpanded = true;
    private bool hasInitializedLayout;

    private static readonly FuncTemplate<Panel?> VerticalItems = new(() => new StackPanel());
    private static readonly FuncTemplate<Panel?> HorizontalItems = new(() => new UniformGrid { Rows = 1 });

    bool ScaffoldParts.IShellNavigationHost.IsMergedMode =>
        MergeWorkspaceNavigation
        && UniversalStyles.TryGetDesign(this, out var design)
        && design is UniversalDesign.Fluent or UniversalDesign.MacOS;

    void ScaffoldParts.IShellNavigationHost.AttachSubNavigation(WorkspaceScaffold owner, Control? subNavigation)
    {
        if (ReferenceEquals(hostedWorkspace, owner) && ReferenceEquals(hostedSubNavigation, subNavigation))
            return;
        ReleaseHostedSubNavigation();
        hostedWorkspace = owner;
        hostedSubNavigation = subNavigation;
        disclosureExpanded = true;
        UpdateMergedEntries(animate: hasInitializedLayout);
        UpdateLayoutState(animate: false);
    }

    void ScaffoldParts.IShellNavigationHost.DetachSubNavigation(WorkspaceScaffold owner)
    {
        if (!ReferenceEquals(hostedWorkspace, owner))
            return;
        ReleaseHostedSubNavigation();
        UpdateMergedEntries(animate: false);
        UpdateLayoutState(animate: false);
    }

    public void NotifySubNavigationInvoked()
    {
        if (appliedLayout is { Overlay: true })
            SetCurrentValue(IsPaneOpenProperty, false);
    }

    void ScaffoldParts.IToggleOwner.RegisterPageToggleHost(Control page)
    {
        if (registeredPageToggleHosts.Add(page))
            UpdateFallbackHeader();
    }

    void ScaffoldParts.IToggleOwner.UnregisterPageToggleHost(Control page)
    {
        if (registeredPageToggleHosts.Remove(page))
            UpdateFallbackHeader();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AddHandler(KeyDownEvent, ShellKeyDown, RoutingStrategies.Bubble);
        UpdateLayoutState(animate: false);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        RemoveHandler(KeyDownEvent, ShellKeyDown);
        ScaffoldOverlaySession.End(ref navigationScope);
        ScaffoldAnimator.Cancel(inlineSpacer!);
        ReleaseHostedSubNavigation();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsPaneOpenProperty && !updatingSizeClass && IsExpandedNavigation())
            expandedPreference = IsPaneOpen;
        if (change.Property == SelectedDestinationProperty)
            disclosureExpanded = true;
        if (change.Property == DestinationsProperty || change.Property == FooterDestinationsProperty)
        {
            if (change.OldValue is INotifyCollectionChanged previous)
                previous.CollectionChanged -= DestinationsChanged;
            if (change.NewValue is INotifyCollectionChanged next)
                next.CollectionChanged += DestinationsChanged;
            appliedLayout = null;
            mergedEntriesDirty = true;
        }
        if (change.Property == MergeWorkspaceNavigationProperty)
        {
            appliedLayout = null;
            mergedEntriesDirty = true;
        }
        if (
            !updatingSizeClass
            && (change.Property.OwnerType == typeof(AppShellScaffold) || change.Property == BoundsProperty)
        )
            UpdateLayoutState(animate: hasInitializedLayout && change.Property == IsPaneOpenProperty);
    }

    private void DestinationsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        appliedLayout = null;
        mergedEntriesDirty = true;
        UpdateLayoutState(animate: false);
    }

    private bool IsExpandedNavigation() =>
        UniversalStyles.TryGetDesign(this, out var design)
        && design switch
        {
            UniversalDesign.MacOS => SizeClass >= WindowSizeClass.Expanded,
            UniversalDesign.Fluent => SizeClass == WindowSizeClass.Large,
            _ => false,
        };

    private bool IsOverlayNavigation() => appliedLayout is { Overlay: true };

    private int DestinationCount() =>
        (Destinations?.Cast<object>().Count() ?? 0) + (FooterDestinations?.Cast<object>().Count() ?? 0);

    private void UpdateLayoutState(bool animate = true)
    {
        if (!UniversalStyles.TryGetDesign(this, out var design) || shellGrid is null)
            return;
        var merged = ((ScaffoldParts.IShellNavigationHost)this).IsMergedMode;
        SetValue(
            ScaffoldParts.NavigationIconProperty,
            design == UniversalDesign.Fluent ? UniversalSymbol.NavigationMenu : UniversalSymbol.SidebarLeft
        );
        SetAndRaise(
            CanTogglePaneProperty,
            ref canTogglePane,
            design != UniversalDesign.Material
                || (SizeClass == WindowSizeClass.Compact && DestinationCount() > BottomDestinationLimit)
        );
        var sizeClassChanged = previousSizeClass != SizeClass;
        if (sizeClassChanged)
        {
            updatingSizeClass = true;
            previousSizeClass = SizeClass;
            SetCurrentValue(IsPaneOpenProperty, IsExpandedNavigation() && (expandedPreference ?? true));
            updatingSizeClass = false;
        }
        var layout = GetSidebarLayout(design, merged);
        var previous = appliedLayout;
        var layoutChanged = previous != layout;
        var shouldAnimate = animate && hasInitializedLayout && !sizeClassChanged;
        if (layoutChanged)
        {
            ArrangeSidebar(layout, previous, shouldAnimate);
            ArrangeDestinationContainers(layout);
            appliedLayout = layout;
        }
        if (layout.Merged)
            SyncMergedDestinations(layout, shouldAnimate);
        else
            SyncListDestinations(layout);
        UpdateShellNavigationHostState(layout);
        UpdateOverlayTransition(layout, previous);
        hasInitializedLayout = true;
    }

    private SidebarLayout GetSidebarLayout(UniversalDesign design, bool merged)
    {
        var material = design == UniversalDesign.Material;
        var fluent = design == UniversalDesign.Fluent;
        var bottom = material && SizeClass == WindowSizeClass.Compact && DestinationCount() <= BottomDestinationLimit;
        var materialRail = material && SizeClass != WindowSizeClass.Compact;
        var fluentRail = fluent && SizeClass != WindowSizeClass.Compact && (!IsExpandedNavigation() || !IsPaneOpen);
        var rail = materialRail || fluentRail;
        var inlineExpanded = !material && IsExpandedNavigation() && IsPaneOpen;
        var inline = rail || inlineExpanded;
        var overlay = !bottom && !materialRail && !inlineExpanded && IsPaneOpen;

        var inlineWidth = ResolveInlineWidth(fluent, materialRail, fluentRail, inlineExpanded);
        var surfaceWidth = ResolveSurfaceWidth(material, fluent, bottom, overlay, inlineWidth);

        return new SidebarLayout(
            design,
            merged,
            material,
            fluent,
            bottom,
            rail && !overlay,
            inline,
            overlay,
            inlineWidth,
            surfaceWidth
        );
    }

    private double ResolveInlineWidth(bool fluent, bool materialRail, bool fluentRail, bool inlineExpanded)
    {
        if (materialRail)
            return MaterialRailWidth;
        if (fluentRail)
            return FluentRailWidth;
        if (!inlineExpanded)
            return 0d;
        if (fluent)
            return FluentPaneWidth;
        return SizeClass == WindowSizeClass.Large ? MacLargePaneWidth : MacExpandedPaneWidth;
    }

    private double ResolveSurfaceWidth(bool material, bool fluent, bool bottom, bool overlay, double inlineWidth)
    {
        if (bottom)
            return double.NaN;
        var available = Bounds.Width > 0 ? Bounds.Width : MacLargePaneWidth;
        double targetOverlayWidth;
        if (material)
            targetOverlayWidth = MaterialDrawerWidth;
        else if (fluent)
            targetOverlayWidth = FluentPaneWidth;
        else
            targetOverlayWidth = OverlayPaneWidth;
        var surfaceWidth = Math.Min(available, targetOverlayWidth);
        if (!overlay && inlineWidth > 0)
            return inlineWidth;
        return surfaceWidth;
    }

    private void ArrangeSidebar(SidebarLayout layout, SidebarLayout? previous, bool animate)
    {
        const double widthEpsilon = 0.5;
        var sameModeWidthToggle =
            animate
            && previous is { } prev
            && !layout.Bottom
            && !prev.Bottom
            && !layout.Overlay
            && !prev.Overlay
            && Math.Abs(prev.InlineWidth - layout.InlineWidth) > widthEpsilon;

        var animatingWidth = ScaffoldAnimator.AnimateInlineWidth(
            inlineSpacer!,
            layout.InlineWidth,
            sameModeWidthToggle,
            () =>
            {
                if (!layout.Overlay && !layout.Bottom && layout.InlineWidth <= 0)
                    navigationLayer!.IsVisible = false;
            }
        );

        var navAccessory = ResolveNavAccessory(layout);
        var headerAccessory =
            !layout.Inline && !layout.Overlay && !layout.Bottom ? CompactFooterAccessory ?? FooterAccessory : null;
        UpdateAccessories(navAccessory, headerAccessory);

        if (layout.Bottom)
            ArrangeBottomNavigation();
        else if (layout.Overlay)
            ArrangeOverlayNavigation(layout);
        else
            ArrangeInlineNavigation(layout, previous, animatingWidth);

        accessoryBorder!.IsVisible = navAccessory is not null && !layout.Bottom;
        paneToggle!.IsVisible = !layout.Bottom && (!layout.Material || layout.Overlay);
        Classes.Set("navigation-rail", layout.CompactRail);
        Classes.Set("navigation-bottom", layout.Bottom);
        Classes.Set("navigation-fluent", layout.Fluent);
        Classes.Set("navigation-merged", layout.Merged);
        UpdateFallbackHeader(layout);
    }

    private object? ResolveNavAccessory(SidebarLayout layout)
    {
        if (!layout.Inline && !layout.Overlay)
            return null;
        return layout.CompactRail ? CompactFooterAccessory ?? FooterAccessory : FooterAccessory;
    }

    private void ArrangeBottomNavigation()
    {
        ScaffoldAnimator.Cancel(navigationLayer!);
        navigationLayer!.IsVisible = true;
        navigationLayer.IsHitTestVisible = true;
        Grid.SetRow(navigationLayer, FooterRow);
        Grid.SetRowSpan(navigationLayer, 1);
        Grid.SetColumnSpan(navigationLayer, ShellColumns);
        navigationSurface!.Width = double.NaN;
        navigationSurface.Height = BottomBarHeight;
        navigationSurface.HorizontalAlignment = HorizontalAlignment.Stretch;
        navigationScrim!.IsVisible = false;
    }

    private void ArrangeOverlayNavigation(SidebarLayout layout)
    {
        Grid.SetRow(navigationLayer!, 0);
        Grid.SetRowSpan(navigationLayer!, ShellRows);
        Grid.SetColumnSpan(navigationLayer!, ShellColumns);
        navigationSurface!.Width = layout.SurfaceWidth;
        navigationSurface.Height = double.NaN;
        navigationSurface.HorizontalAlignment = HorizontalAlignment.Left;
        navigationScrim!.IsVisible = true;
    }

    private void ArrangeInlineNavigation(SidebarLayout layout, SidebarLayout? previous, bool sameModeWidthToggle)
    {
        Grid.SetRow(navigationLayer!, 0);
        Grid.SetRowSpan(navigationLayer!, ShellRows);
        Grid.SetColumnSpan(navigationLayer!, 1);
        var keepVisibleDuringCollapse = sameModeWidthToggle && layout.InlineWidth <= 0;
        navigationLayer!.IsVisible = layout.InlineWidth > 0 || keepVisibleDuringCollapse;
        navigationLayer.IsHitTestVisible = layout.InlineWidth > 0;
        if (layout.Fluent && layout.InlineWidth > 0)
        {
            navigationSurface!.Width = double.NaN;
            navigationSurface.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
        else
        {
            navigationSurface!.Width =
                layout.InlineWidth > 0 ? layout.SurfaceWidth : (previous?.SurfaceWidth ?? layout.SurfaceWidth);
            navigationSurface.HorizontalAlignment =
                layout.InlineWidth <= 0 ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        }
        navigationSurface.Height = double.NaN;
        navigationScrim!.IsVisible = false;
    }

    private void UpdateOverlayTransition(SidebarLayout layout, SidebarLayout? previous)
    {
        if (layout.Overlay)
        {
            ScaffoldOverlaySession.Update(
                ref navigationScope,
                visible: true,
                navigationLayer!,
                navigationSurface!,
                navigationScrim,
                direction: -1,
                hideOverlayOnClose: !layout.Inline
            );
        }
        else if (previous is { Overlay: true })
        {
            var hideAfterClose = !layout.Inline && !layout.Bottom;
            ScaffoldOverlaySession.End(
                ref navigationScope,
                animateClose: hideAfterClose,
                hideOverlayOnClose: hideAfterClose
            );
            if (!hideAfterClose)
            {
                navigationLayer!.IsVisible = true;
                navigationLayer.IsHitTestVisible = true;
                navigationScrim!.IsVisible = false;
                navigationScrim.Opacity = 0;
            }
        }
        else
        {
            ScaffoldOverlaySession.End(ref navigationScope);
        }
    }

    private void ArrangeDestinationContainers(SidebarLayout layout)
    {
        var showMerged = layout.Merged && !layout.Bottom;
        mergedScroll!.IsVisible = showMerged;
        mainNavigation!.IsVisible = !showMerged;
        footerNavigation!.IsVisible = !showMerged && FooterDestinations?.Cast<object>().Any() == true;
        if (showMerged)
        {
            navigationItems!.RowDefinitions = new RowDefinitions("Auto,*,Auto");
            navigationItems.ColumnDefinitions = new ColumnDefinitions("*");
            Grid.SetRow(mergedScroll, 1);
            Grid.SetRow(accessoryBorder!, FooterRow);
            return;
        }
        var mainCount = Destinations?.Cast<object>().Count() ?? 0;
        var footerCount = FooterDestinations?.Cast<object>().Count() ?? 0;
        navigationItems!.RowDefinitions = layout.Bottom
            ? new RowDefinitions("*")
            : new RowDefinitions("Auto,*,Auto,Auto");
        var mainWidth = mainCount > 0 ? new GridLength(mainCount, GridUnitType.Star) : new GridLength(0);
        var footerWidth = footerCount > 0 ? new GridLength(footerCount, GridUnitType.Star) : new GridLength(0);
        navigationItems.ColumnDefinitions = layout.Bottom
            ? new ColumnDefinitions { new(mainWidth), new(footerWidth) }
            : new ColumnDefinitions("*");
        Grid.SetRow(mainNavigation, layout.Bottom ? 0 : 1);
        Grid.SetRow(footerNavigation, layout.Bottom ? 0 : FooterRow);
        Grid.SetColumn(footerNavigation, layout.Bottom ? 1 : 0);
        Grid.SetRow(accessoryBorder!, AccessoryRow);
        ApplyNavigationTemplate(mainNavigation, layout);
        ApplyNavigationTemplate(footerNavigation, layout);
    }

    private void ApplyNavigationTemplate(ListBox list, SidebarLayout layout)
    {
        var compact = layout.CompactRail || layout.Bottom;
        list.Classes.Set("rail", compact);
        list.ItemsPanel = layout.Bottom ? HorizontalItems : VerticalItems;
        list.ItemTemplate = compact ? compactTemplate : regularTemplate;
        var scrollVisibility = layout.Bottom ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        ScrollViewer.SetVerticalScrollBarVisibility(list, scrollVisibility);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
    }

    private void SyncMergedDestinations(SidebarLayout layout, bool animate)
    {
        if (mergedEntriesDirty)
        {
            mergedEntriesDirty = false;
            foreach (var entry in mergedEntries)
                entry.ReleaseHostedSubNavigation();
            mergedEntries.Clear();
            mergedMainPanel!.Children.Clear();
            mergedFooterPanel!.Children.Clear();
            foreach (var destination in Destinations?.Cast<object>() ?? [])
            {
                var entry = new MergedDestinationEntry(this, destination, layout.Fluent);
                mergedEntries.Add(entry);
                mergedMainPanel.Children.Add(entry);
            }
            var footerItems = FooterDestinations?.Cast<object>().ToArray() ?? [];
            mergedDivider!.IsVisible = footerItems.Length > 0;
            foreach (var destination in footerItems)
            {
                var entry = new MergedDestinationEntry(this, destination, layout.Fluent);
                mergedEntries.Add(entry);
                mergedFooterPanel.Children.Add(entry);
            }
        }
        UpdateMergedEntries(animate);
        UpdateNavAccessory(layout);
    }

    private void UpdateMergedEntries(bool animate)
    {
        var compactRail = appliedLayout is { CompactRail: true };
        foreach (var entry in mergedEntries)
        {
            var selected = Equals(entry.Destination, SelectedDestination);
            entry.UpdateState(
                selected,
                compactRail,
                disclosureExpanded,
                selected ? hostedWorkspace : null,
                selected ? hostedSubNavigation : null,
                animate
            );
        }
    }

    private void SyncListDestinations(SidebarLayout layout)
    {
        SyncList(mainNavigation!, Destinations);
        SyncList(footerNavigation!, FooterDestinations);
        footerNavigation!.IsVisible = FooterDestinations?.Cast<object>().Any() == true;
        UpdateNavAccessory(layout);
    }

    private void UpdateNavAccessory(SidebarLayout layout)
    {
        if (layout.Inline || layout.Overlay)
        {
            var navAccessory = layout.CompactRail ? CompactFooterAccessory ?? FooterAccessory : FooterAccessory;
            UpdateAccessories(navAccessory, null);
            accessoryBorder!.IsVisible = navAccessory is not null && !layout.Bottom;
        }
    }

    private void SyncList(ListBox list, System.Collections.IEnumerable? items)
    {
        if (!ReferenceEquals(list.ItemsSource, items))
            list.ItemsSource = items;
        var selected = items?.Cast<object>().Contains(SelectedDestination) == true ? SelectedDestination : null;
        if (!Equals(list.SelectedItem, selected))
            list.SelectedItem = selected;
    }

    private void ActivateMergedDestination(object destination)
    {
        var alreadySelected = Equals(SelectedDestination, destination);
        if (alreadySelected)
        {
            if (appliedLayout is { CompactRail: true })
            {
                SetCurrentValue(IsPaneOpenProperty, true);
                disclosureExpanded = true;
            }
            else if (hostedSubNavigation is not null)
            {
                disclosureExpanded = !disclosureExpanded;
                UpdateMergedEntries(animate: true);
            }
            return;
        }
        disclosureExpanded = true;
        SetCurrentValue(SelectedDestinationProperty, destination);
        if (appliedLayout is { Overlay: true } && hostedSubNavigation is null)
            SetCurrentValue(IsPaneOpenProperty, false);
    }

    private void DestinationInvoked()
    {
        if (IsOverlayNavigation())
            SetCurrentValue(IsPaneOpenProperty, false);
    }

    private void UpdateShellNavigationHostState(SidebarLayout layout)
    {
        var needsShellToggle = CanTogglePane && !layout.Inline && !layout.Overlay;
        bodyGrid!.SetValue(ScaffoldParts.NavigationVisibleProperty, needsShellToggle);
        UpdateFallbackHeader(layout);
    }

    private void UpdateFallbackHeader(SidebarLayout? explicitLayout = null)
    {
        if (shellHeader is null || headerToggle is null)
            return;
        var layout = explicitLayout ?? appliedLayout;
        if (layout is null)
            return;
        var needsShellToggle = CanTogglePane && !layout.Value.Inline && !layout.Value.Overlay;
        var pageHostsToggle = registeredPageToggleHosts.Any(page => page.IsEffectivelyVisible);
        var hasHeaderAccessory = headerAccessoryHost?.Content is not null;
        shellHeader.IsVisible = (needsShellToggle && !pageHostsToggle) || (layout.Value.Bottom && hasHeaderAccessory);
        headerToggle.IsVisible = needsShellToggle && !pageHostsToggle;
    }

    private void ReleaseHostedSubNavigation()
    {
        foreach (var entry in mergedEntries)
            entry.ReleaseHostedSubNavigation();
        hostedSubNavigation = null;
        hostedWorkspace = null;
    }

    private void TogglePane()
    {
        if (CanTogglePane)
            SetCurrentValue(IsPaneOpenProperty, !IsPaneOpen);
    }

    private void UpdateAccessories(object? navigation, object? header)
    {
        if (accessoryHost is null || headerAccessoryHost is null)
            return;
        if (!ReferenceEquals(accessoryHost.Content, navigation))
            accessoryHost.Content = null;
        if (!ReferenceEquals(headerAccessoryHost.Content, header))
            headerAccessoryHost.Content = null;
        accessoryHost.Content = navigation;
        headerAccessoryHost.Content = header;
    }

    private void ShellKeyDown(object? sender, KeyEventArgs e)
    {
        var toggle =
            CanTogglePane
            && OperatingSystem.IsMacOS()
            && e.Key == Key.S
            && e.KeyModifiers == (KeyModifiers.Meta | KeyModifiers.Alt);
        var dismiss = e.Key == Key.Escape && IsPaneOpen && IsOverlayNavigation();
        if ((!toggle && !dismiss) || TextInputComposition.IsComposing(ScaffoldParts.Focused(this)))
            return;
        if (toggle)
            TogglePane();
        else
            SetCurrentValue(IsPaneOpenProperty, false);
        e.Handled = true;
    }

    private readonly record struct SidebarLayout(
        UniversalDesign Design,
        bool Merged,
        bool Material,
        bool Fluent,
        bool Bottom,
        bool CompactRail,
        bool Inline,
        bool Overlay,
        double InlineWidth,
        double SurfaceWidth
    );
}
