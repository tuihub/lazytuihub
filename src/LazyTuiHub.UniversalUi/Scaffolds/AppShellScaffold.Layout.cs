using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using FluentAvalonia.UI.Controls;

namespace LazyTuiHub.UniversalUi;

public sealed partial class AppShellScaffold
{
    private const int BottomDestinationLimit = 5;
    private const int ShellRows = 3;
    private const int ShellColumns = 2;
    private const int FooterRow = 2;
    private const int AccessoryRow = 3;
    private const double FluentRailWidth = 48;
    private const double FluentPaneWidth = 216;
    private const double MaterialRailWidth = 88;
    private const double MaterialDrawerWidth = 360;
    private const double BottomBarHeight = 64;
    private const double MacLargePaneWidth = 210;
    private const double MacExpandedPaneWidth = 200;
    private ScaffoldOverlaySession? navigationScope;
    private WindowSizeClass? previousSizeClass;
    private SidebarLayout? appliedLayout;
    private bool? expandedPreference;
    private bool updatingSizeClass;
    private static readonly FuncTemplate<Panel?> VerticalItems = new(() => new StackPanel());
    private static readonly FuncTemplate<Panel?> HorizontalItems = new(() => new UniformGrid { Rows = 1 });

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AddHandler(KeyDownEvent, ShellKeyDown, RoutingStrategies.Bubble);
        UpdateLayoutState();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        RemoveHandler(KeyDownEvent, ShellKeyDown);
        ScaffoldOverlaySession.End(ref navigationScope);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsPaneOpenProperty && !updatingSizeClass && IsExpandedNavigation())
            expandedPreference = IsPaneOpen;
        if (change.Property == DestinationsProperty || change.Property == FooterDestinationsProperty)
        {
            if (change.OldValue is INotifyCollectionChanged previous)
                previous.CollectionChanged -= DestinationsChanged;
            if (change.NewValue is INotifyCollectionChanged next)
                next.CollectionChanged += DestinationsChanged;
            appliedLayout = null;
        }
        if (change.Property.OwnerType == typeof(AppShellScaffold) || change.Property == BoundsProperty)
            UpdateLayoutState();
    }

    private void DestinationsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        appliedLayout = null;
        UpdateLayoutState();
    }

    private bool IsExpandedNavigation() =>
        UniversalStyles.TryGetDesign(this, out var design)
        && (
            design == UniversalDesign.MacOS ? SizeClass >= WindowSizeClass.Expanded : SizeClass == WindowSizeClass.Large
        );

    private bool IsOverlayNavigation() =>
        !IsExpandedNavigation()
        && !(
            UniversalStyles.TryGetDesign(this, out var design)
            && design == UniversalDesign.Material
            && (SizeClass != WindowSizeClass.Compact || DestinationCount() <= BottomDestinationLimit)
        );

    private int DestinationCount() =>
        (Destinations?.Cast<object>().Count() ?? 0) + (FooterDestinations?.Cast<object>().Count() ?? 0);

    private void UpdateLayoutState()
    {
        if (!UniversalStyles.TryGetDesign(this, out var design) || (fluentNavigation is null && shellGrid is null))
            return;
        SetAndRaise(
            CanTogglePaneProperty,
            ref canTogglePane,
            design != UniversalDesign.Material
                || (SizeClass == WindowSizeClass.Compact && DestinationCount() > BottomDestinationLimit)
        );
        if (previousSizeClass != SizeClass)
        {
            updatingSizeClass = true;
            previousSizeClass = SizeClass;
            SetCurrentValue(IsPaneOpenProperty, IsExpandedNavigation() && (expandedPreference ?? true));
            updatingSizeClass = false;
        }
        if (fluentNavigation is not null)
        {
            UpdateFluentNavigation();
            return;
        }
        var layout = GetSidebarLayout(design);
        var layoutChanged = appliedLayout != layout;
        if (layoutChanged)
        {
            ArrangeSidebar(layout);
            ArrangeDestinationGrid(layout);
            appliedLayout = layout;
        }
        SyncDestinations(layout);
        ScaffoldOverlaySession.Update(
            ref navigationScope,
            layout.Overlay,
            navigationLayer!,
            navigationSurface!,
            direction: -1
        );
    }

    private void UpdateFluentNavigation()
    {
        var compactBar = SizeClass == WindowSizeClass.Compact && !IsPaneOpen;
        object? navigationAccessory = IsPaneOpen ? FooterAccessory : CompactFooterAccessory ?? FooterAccessory;
        if (compactBar)
            navigationAccessory = null;
        UpdateAccessories(navigationAccessory, compactBar ? CompactFooterAccessory ?? FooterAccessory : null);
        fluentNavigation!.AlwaysShowHeader = compactBar && headerAccessoryHost?.Content is not null;
        if (!ReferenceEquals(fluentNavigation.MenuItemsSource, Destinations))
            fluentNavigation.MenuItemsSource = Destinations;
        if (!ReferenceEquals(fluentNavigation.FooterMenuItemsSource, FooterDestinations))
            fluentNavigation.FooterMenuItemsSource = FooterDestinations;
        if (!Equals(fluentNavigation.SelectedItem, SelectedDestination))
            fluentNavigation.SelectedItem = SelectedDestination;
        if (fluentNavigation.IsPaneOpen != IsPaneOpen)
            fluentNavigation.SetCurrentValue(FANavigationView.IsPaneOpenProperty, IsPaneOpen);
    }

    private SidebarLayout GetSidebarLayout(UniversalDesign design)
    {
        var material = design == UniversalDesign.Material;
        var bottom = material && SizeClass == WindowSizeClass.Compact && DestinationCount() <= BottomDestinationLimit;
        var rail = material && SizeClass != WindowSizeClass.Compact;
        var inline = rail || (!material && IsExpandedNavigation() && IsPaneOpen);
        var overlay = !bottom && !inline && IsPaneOpen;
        var inlineWidth = 0d;
        if (rail)
            inlineWidth = MaterialRailWidth;
        else if (inline)
            inlineWidth = SizeClass == WindowSizeClass.Large ? MacLargePaneWidth : MacExpandedPaneWidth;
        var available = Bounds.Width > 0 ? Bounds.Width : MacLargePaneWidth;
        var surfaceWidth = Math.Min(available, material ? MaterialDrawerWidth : MacLargePaneWidth);
        if (bottom)
            surfaceWidth = double.NaN;
        else if (inline)
            surfaceWidth = inlineWidth;
        return new SidebarLayout(material, bottom, rail, inline, overlay, inlineWidth, surfaceWidth);
    }

    private void ArrangeSidebar(SidebarLayout layout)
    {
        shellGrid!.ColumnDefinitions[0].Width = new GridLength(layout.InlineWidth);
        object? navAccessory = null;
        if (layout.Inline || layout.Overlay)
            navAccessory = layout.Rail ? CompactFooterAccessory ?? FooterAccessory : FooterAccessory;
        var headerAccessory = !layout.Inline && !layout.Overlay ? CompactFooterAccessory ?? FooterAccessory : null;
        UpdateAccessories(navAccessory, headerAccessory);
        shellHeader!.IsVisible = !layout.Inline && (!layout.Bottom || headerAccessory is not null);
        headerToggle!.IsVisible = !layout.Bottom;
        navigationLayer!.IsVisible = layout.Inline || layout.Overlay || layout.Bottom;
        Grid.SetRow(navigationLayer, layout.Bottom ? FooterRow : 0);
        Grid.SetRowSpan(navigationLayer, layout.Bottom ? 1 : ShellRows);
        Grid.SetColumnSpan(navigationLayer, layout.Overlay || layout.Bottom ? ShellColumns : 1);
        navigationSurface!.Width = layout.SurfaceWidth;
        navigationSurface.Height = layout.Bottom ? BottomBarHeight : double.NaN;
        navigationSurface.HorizontalAlignment = layout.Bottom ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
        navigationScrim!.IsVisible = layout.Overlay;
        accessoryBorder!.IsVisible = navAccessory is not null;
        paneToggle!.IsVisible = !layout.Material;
        Classes.Set("navigation-rail", layout.Rail);
        Classes.Set("navigation-bottom", layout.Bottom);
    }

    private void ArrangeDestinationGrid(SidebarLayout layout)
    {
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
        Grid.SetRow(mainNavigation!, layout.Bottom ? 0 : 1);
        Grid.SetRow(footerNavigation!, layout.Bottom ? 0 : FooterRow);
        Grid.SetColumn(footerNavigation!, layout.Bottom ? 1 : 0);
        ApplyNavigationTemplate(mainNavigation!, layout);
        ApplyNavigationTemplate(footerNavigation!, layout);
    }

    private void ApplyNavigationTemplate(ListBox list, SidebarLayout layout)
    {
        var compact = layout.Rail || layout.Bottom;
        list.Classes.Set("rail", compact);
        list.ItemsPanel = layout.Bottom ? HorizontalItems : VerticalItems;
        list.ItemTemplate = compact ? compactTemplate : regularTemplate;
    }

    private void SyncDestinations(SidebarLayout layout)
    {
        SyncList(mainNavigation!, Destinations);
        SyncList(footerNavigation!, FooterDestinations);
        footerNavigation!.IsVisible = FooterDestinations?.Cast<object>().Any() == true;
        if (layout.Inline || layout.Overlay)
        {
            var navAccessory = layout.Rail ? CompactFooterAccessory ?? FooterAccessory : FooterAccessory;
            UpdateAccessories(navAccessory, null);
            accessoryBorder!.IsVisible = navAccessory is not null;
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

    private readonly record struct SidebarLayout(
        bool Material,
        bool Bottom,
        bool Rail,
        bool Inline,
        bool Overlay,
        double InlineWidth,
        double SurfaceWidth
    );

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
}
