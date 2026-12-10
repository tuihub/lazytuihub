using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace LazyTuiHub.UniversalUi;

public sealed partial class AppShellScaffold
{
    private const int HeaderAccessoryColumn = 2;
    private Grid? shellGrid;
    private Border? inlineSpacer;
    private Grid? bodyGrid;
    private Grid? navigationLayer;
    private Border? navigationSurface;
    private Border? navigationScrim;
    private Grid? navigationItems;
    private ScrollViewer? mergedScroll;
    private StackPanel? mergedMainPanel;
    private Separator? mergedDivider;
    private StackPanel? mergedFooterPanel;
    private ListBox? mainNavigation;
    private ListBox? footerNavigation;
    private Border? accessoryBorder;
    private ContentControl? accessoryHost;
    private ContentControl? headerAccessoryHost;
    private Control? shellHeader;
    private ActionButton? paneToggle;
    private ActionButton? headerToggle;
    private IDataTemplate? regularTemplate;
    private IDataTemplate? compactTemplate;

    private Grid BuildTemplate()
    {
        var design = UniversalStyles.GetDesign(this);
        var fluent = design == UniversalDesign.Fluent;
        var toggleIcon = fluent ? UniversalSymbol.NavigationMenu : UniversalSymbol.SidebarLeft;

        bodyGrid = BuildBody();
        regularTemplate = new FuncDataTemplate<object>((item, _) => new DestinationContent(this, item, false, fluent));
        compactTemplate = new FuncDataTemplate<object>((item, _) => new DestinationContent(this, item, true, fluent));
        mainNavigation = CreateNavigation();
        footerNavigation = CreateNavigation();
        mergedScroll = BuildMergedNavigation();
        shellHeader = BuildShellHeader(toggleIcon);
        navigationLayer = BuildNavigationLayer(toggleIcon);

        inlineSpacer = new Border { Width = 0, IsHitTestVisible = false };
        Grid.SetRowSpan(inlineSpacer, ShellRows);
        Grid.SetColumn(bodyGrid, 1);
        Grid.SetRow(bodyGrid, 1);
        Grid.SetColumn(shellHeader, 1);
        Grid.SetRowSpan(navigationLayer, ShellRows);

        shellGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            ClipToBounds = true,
            Children = { inlineSpacer, shellHeader, bodyGrid, navigationLayer },
        };
        return shellGrid;
    }

    private static Grid BuildBody()
    {
        var banner = ScaffoldParts.Slot(GlobalBannerProperty, "universal-shell-banner");
        var content = new TransitioningContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Classes = { "universal-shell-page" },
            PageTransition = new DesignPageTransition(),
            [!ContentControl.ContentProperty] = new TemplateBinding(ContentProperty),
        };
        Grid.SetRow(content, 1);
        return new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            Classes = { "universal-shell-content" },
            Children = { banner, content },
        };
    }

    private ScrollViewer BuildMergedNavigation()
    {
        mergedMainPanel = new StackPanel { Classes = { "universal-shell-merged-section" } };
        mergedDivider = new Separator { Classes = { "universal-shell-merged-divider" } };
        mergedFooterPanel = new StackPanel { Classes = { "universal-shell-merged-section" } };
        var footerStack = new StackPanel
        {
            Classes = { "universal-shell-merged-footer" },
            Children = { mergedDivider, mergedFooterPanel },
        };
        Grid.SetRow(footerStack, FooterRow);
        var mergedGrid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Classes = { "universal-shell-merged-body" },
            Children = { mergedMainPanel, footerStack },
        };
        var scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = mergedGrid,
            IsVisible = false,
        };
        scroll.PointerReleased += MergedNavigationPointerReleased;
        scroll.KeyUp += MergedNavigationKeyUp;
        return scroll;
    }

    private Border BuildShellHeader(UniversalSymbol toggleIcon)
    {
        headerToggle = ScaffoldParts.IconButton("Toggle navigation", toggleIcon);
        headerToggle.Click += (_, _) => TogglePane();
        var selectedTitle = new ContentControl
        {
            [!ContentControl.ContentProperty] = new TemplateBinding(SelectedDestinationProperty),
            [!ContentControl.ContentTemplateProperty] = new TemplateBinding(DestinationTemplateProperty),
            VerticalAlignment = VerticalAlignment.Center,
            Classes = { "item-title" },
        };
        if (DestinationTemplate is null && DestinationLabelBinding is { } labelBinding)
        {
            selectedTitle.Bind(DataContextProperty, new TemplateBinding(SelectedDestinationProperty));
            selectedTitle.Bind(ContentControl.ContentProperty, labelBinding);
        }
        Grid.SetColumn(selectedTitle, 1);
        headerAccessoryHost = new ContentControl { Classes = { "universal-shell-compact-accessory" } };
        Grid.SetColumn(headerAccessoryHost, HeaderAccessoryColumn);
        const double headerSpacing = 8;
        return new Border
        {
            Classes = { "universal-shell-header" },
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = headerSpacing,
                Children = { headerToggle, selectedTitle, headerAccessoryHost },
            },
        };
    }

    private Grid BuildNavigationLayer(UniversalSymbol toggleIcon)
    {
        paneToggle = ScaffoldParts.IconButton("Toggle navigation", toggleIcon);
        paneToggle.Classes.Add("universal-shell-pane-toggle");
        paneToggle.Click += (_, _) => TogglePane();
        accessoryHost = new ContentControl { Classes = { "universal-shell-accessory-content" } };
        accessoryBorder = new Border { Classes = { "universal-shell-accessory" }, Child = accessoryHost };
        navigationItems = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto"),
            Children = { paneToggle, mainNavigation!, mergedScroll!, footerNavigation!, accessoryBorder },
        };
        Grid.SetRow(mainNavigation!, 1);
        Grid.SetRow(mergedScroll!, 1);
        Grid.SetRow(footerNavigation!, FooterRow);
        Grid.SetRow(accessoryBorder, AccessoryRow);
        navigationSurface = new Border
        {
            Classes = { "universal-shell-navigation" },
            Child = navigationItems,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        navigationScrim = new Border
        {
            Classes = { "universal-scaffold-scrim" },
            IsVisible = false,
            Opacity = 0,
        };
        navigationScrim.PointerPressed += (_, e) =>
        {
            SetCurrentValue(IsPaneOpenProperty, false);
            e.Handled = true;
        };
        return new Grid { ClipToBounds = true, Children = { navigationScrim, navigationSurface } };
    }

    private ListBox CreateNavigation()
    {
        var list = new ListBox { Classes = { "universal-shell-destinations" }, ItemTemplate = regularTemplate };
        list.SelectionChanged += (_, e) =>
        {
            if (e.AddedItems.Count > 0)
                SetCurrentValue(SelectedDestinationProperty, list.SelectedItem);
        };
        list.PointerReleased += (_, e) =>
        {
            if (e.Source is Visual source && source.GetSelfAndVisualAncestors().OfType<ListBoxItem>().Any())
                DestinationInvoked();
        };
        list.KeyUp += (_, e) =>
        {
            if (e.Key == Key.Enter)
                DestinationInvoked();
        };
        list.ContainerPrepared += (_, e) =>
        {
            if (DestinationLabelBinding is { } label)
            {
                e.Container.Bind(AutomationProperties.NameProperty, label);
                e.Container.Bind(ToolTip.TipProperty, label);
            }
        };
        return list;
    }

    private void MergedNavigationPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (
            e.Source is Visual source
            && source
                .GetSelfAndVisualAncestors()
                .OfType<Border>()
                .Any(border => border.Classes.Contains("universal-shell-subnav-host"))
            && source.GetSelfAndVisualAncestors().Any(ancestor => ancestor is ListBoxItem or Button)
        )
            NotifySubNavigationInvoked();
    }

    private void MergedNavigationKeyUp(object? sender, KeyEventArgs e)
    {
        if (
            e.Key == Key.Enter
            && e.Source is Visual source
            && source
                .GetSelfAndVisualAncestors()
                .OfType<Border>()
                .Any(border => border.Classes.Contains("universal-shell-subnav-host"))
            && source.GetSelfAndVisualAncestors().OfType<SelectingItemsControl>().Any()
        )
            NotifySubNavigationInvoked();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        ScaffoldOverlaySession.End(ref navigationScope);
        appliedLayout = null;
        mergedEntriesDirty = true;
        base.OnApplyTemplate(e);
        SetValue(ScaffoldParts.ShellHostProperty, this);
        SetValue(ScaffoldParts.ToggleOwnerProperty, this);
        SetValue(ScaffoldParts.NavigationCommandProperty, new ScaffoldParts.Command(TogglePane));
        SetValue(ScaffoldParts.NavigationLabelProperty, "Toggle navigation");
        UpdateLayoutState(animate: false);
    }
}
