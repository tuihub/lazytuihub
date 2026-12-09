using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;

namespace LazyTuiHub.UniversalUi;

public sealed partial class AppShellScaffold
{
    private const int HeaderAccessoryColumn = 2;
    private FluentShellNavigation? fluentNavigation;
    private Grid? shellGrid;
    private Grid? navigationLayer;
    private Border? navigationSurface;
    private Border? navigationScrim;
    private Grid? navigationItems;
    private ListBox? mainNavigation;
    private ListBox? footerNavigation;
    private Border? accessoryBorder;
    private ContentControl? accessoryHost;
    private ContentControl? headerAccessoryHost;
    private Control? shellHeader;
    private Button? paneToggle;
    private Button? headerToggle;
    private IDataTemplate? regularTemplate;
    private IDataTemplate? compactTemplate;

    private Control BuildTemplate()
    {
        var body = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Classes = { "universal-shell-content" } };
        var banner = ScaffoldParts.Slot(GlobalBannerProperty, "universal-shell-banner");
        var content = ScaffoldParts.Slot(ContentProperty, "universal-shell-page");
        Grid.SetRow(content, 1);
        body.Children.Add(banner);
        body.Children.Add(content);
        return UniversalStyles.GetDesign(this) == UniversalDesign.Fluent
            ? BuildFluentNavigation(body)
            : BuildSidebar(body);
    }

    private FluentShellNavigation BuildFluentNavigation(Control body)
    {
        accessoryHost = new ContentControl { Classes = { "universal-shell-accessory" } };
        headerAccessoryHost = new ContentControl { Classes = { "universal-shell-compact-accessory" } };
        fluentNavigation = new FluentShellNavigation
        {
            IsSettingsVisible = false,
            IsBackButtonVisible = false,
            AlwaysShowHeader = false,
            CompactPaneLength = FluentRailWidth,
            OpenPaneLength = FluentPaneWidth,
            CompactModeThresholdWidth = ScaffoldViewport.MediumWidth,
            ExpandedModeThresholdWidth = ScaffoldViewport.LargeWidth,
            MenuItemTemplate = new FuncDataTemplate<object>((item, _) => new FluentDestination(this, item)),
            PaneFooter = accessoryHost,
            Header = headerAccessoryHost,
            Content = body,
        };
        fluentNavigation.PropertyChanged += (_, e) =>
        {
            if (e.Property == FANavigationView.SelectedItemProperty)
                SetCurrentValue(SelectedDestinationProperty, fluentNavigation.SelectedItem);
            else if (e.Property == FANavigationView.IsPaneOpenProperty)
                SetCurrentValue(IsPaneOpenProperty, fluentNavigation.IsPaneOpen);
        };
        return fluentNavigation;
    }

    private Grid BuildSidebar(Control body)
    {
        regularTemplate = new FuncDataTemplate<object>((item, _) => new DestinationContent(this, item, false));
        compactTemplate = new FuncDataTemplate<object>((item, _) => new DestinationContent(this, item, true));
        mainNavigation = CreateNavigation();
        footerNavigation = CreateNavigation();
        paneToggle = ScaffoldParts.IconButton("Toggle navigation", UniversalSymbol.SidebarLeft);
        paneToggle.Classes.Add("universal-shell-pane-toggle");
        paneToggle.Click += (_, _) => TogglePane();
        headerToggle = ScaffoldParts.IconButton("Toggle navigation", UniversalSymbol.SidebarLeft);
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
        shellHeader = new Border
        {
            Classes = { "universal-shell-header" },
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = headerSpacing,
                Children = { headerToggle, selectedTitle, headerAccessoryHost },
            },
        };
        accessoryHost = new ContentControl { Classes = { "universal-shell-accessory-content" } };
        accessoryBorder = new Border { Classes = { "universal-shell-accessory" }, Child = accessoryHost };
        navigationItems = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto"),
            Children = { paneToggle, mainNavigation, footerNavigation, accessoryBorder },
        };
        Grid.SetRow(mainNavigation, 1);
        Grid.SetRow(footerNavigation, FooterRow);
        Grid.SetRow(accessoryBorder, AccessoryRow);
        navigationSurface = new Border
        {
            Classes = { "universal-shell-navigation" },
            Child = navigationItems,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        navigationScrim = new Border { Classes = { "universal-scaffold-scrim" }, IsVisible = false };
        navigationScrim.PointerPressed += (_, e) =>
        {
            SetCurrentValue(IsPaneOpenProperty, false);
            e.Handled = true;
        };
        navigationLayer = new Grid { Children = { navigationScrim, navigationSurface } };
        Grid.SetColumn(body, 1);
        Grid.SetRow(body, 1);
        Grid.SetColumn(shellHeader, 1);
        Grid.SetRowSpan(navigationLayer, ShellRows);
        shellGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            ClipToBounds = true,
            Children = { shellHeader, body, navigationLayer },
        };
        return shellGrid;
    }

    private ListBox CreateNavigation()
    {
        var list = new ListBox { Classes = { "universal-shell-destinations" }, ItemTemplate = regularTemplate };
        list.SelectionChanged += (_, e) =>
        {
            if (e.AddedItems.Count > 0)
            {
                SetCurrentValue(SelectedDestinationProperty, list.SelectedItem);
            }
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

    private void DestinationInvoked()
    {
        if (IsOverlayNavigation())
            SetCurrentValue(IsPaneOpenProperty, false);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        ScaffoldOverlaySession.End(ref navigationScope);
        appliedLayout = null;
        base.OnApplyTemplate(e);
        UpdateLayoutState();
    }

    private sealed class FluentShellNavigation : FANavigationView
    {
        private Button? toggleButton;
        private Button? closeButton;

        protected override Type StyleKeyOverride => typeof(FANavigationView);

        protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
        {
            DetachNames(toggleButton);
            DetachNames(closeButton);
            base.OnApplyTemplate(e);
            toggleButton = e.NameScope.Find<Button>("TogglePaneButton");
            closeButton = e.NameScope.Find<Button>("NavigationViewCloseButton");
            AttachName(toggleButton);
            AttachName(closeButton);
        }

        private void AttachName(Button? button)
        {
            if (button is null)
                return;
            button.PropertyChanged += NavigationButtonChanged;
            UpdateName(button);
        }

        private void DetachNames(Button? button)
        {
            if (button is not null)
                button.PropertyChanged -= NavigationButtonChanged;
        }

        private void NavigationButtonChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == ToolTip.TipProperty && sender is Button button)
                UpdateName(button);
        }

        private void UpdateName(Button button)
        {
            var text = ToolTip.GetTip(button) as string;
            if (string.IsNullOrWhiteSpace(text))
                text = ReferenceEquals(button, closeButton) ? "Close navigation" : "Toggle navigation";
            AutomationProperties.SetName(button, text);
        }
    }
}
