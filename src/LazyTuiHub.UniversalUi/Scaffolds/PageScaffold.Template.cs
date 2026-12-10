using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace LazyTuiHub.UniversalUi;

public sealed partial class PageScaffold
{
    private const int TitleColumn = 2;
    private const int SearchColumn = 3;
    private const int ActionsColumn = 4;
    private const int HeaderColumns = 5;
    private const int BannerRow = 2;
    private const int FilterRow = 3;
    private const int BodyRow = 4;
    private const double InlineSearchWithActionsWidth = 820;
    private const double InlineSearchOnlyWidth = 520;
    private const double SearchWidth = 220;
    private const double EmptyWidth = 400;
    private const double DefaultBoundedBodyWidth = 720;
    private const double CompactActionsCapWidth = 600;
    private const double CompactActionsRatio = 0.65;
    private const double MinCompactActionsWidth = 160;
    private Grid? header;
    private ActionButton? navigationButton;
    private ScaffoldParts.IToggleOwner? registeredToggleOwner;
    private ContentControl? leadingHost;
    private ContentControl? searchHost;
    private ContentControl? actionsHost;
    private ContentControl? filterHost;
    private ContentControl? bannerHost;
    private Grid? canvas;
    private ContentControl? bodyHost;
    private ScrollViewer? bodyScroll;
    private Grid? bodyFrame;
    private ColumnDefinition? bodyColumn;
    private ContentControl? emptyHost;
    private ScrollViewer? emptyScroll;
    private TextBlock? titleText;
    private TextBlock? subtitleText;
    private ProgressIndicator? progress;
    private Control? observedBanner;
    private Control? observedFilter;
    private bool bodyInScroll;

    public PageScaffold() =>
        ScaffoldViewport.Observe(this, value => Classes.Set("compact", value < WindowSizeClass.Expanded));

    private Grid BuildTemplate()
    {
        navigationButton = ScaffoldParts.IconButton("Show navigation", UniversalSymbol.SidebarLeft);
        leadingHost = ScaffoldParts.Slot(HeaderLeadingProperty, "universal-page-leading");
        Grid.SetColumn(leadingHost, 1);
        titleText = new TextBlock
        {
            Classes = { "page-title" },
            TextTrimming = TextTrimming.CharacterEllipsis,
            [!TextBlock.TextProperty] = new TemplateBinding(TitleProperty),
        };
        subtitleText = new TextBlock
        {
            Classes = { "caption" },
            TextTrimming = TextTrimming.CharacterEllipsis,
            [!TextBlock.TextProperty] = new TemplateBinding(SubtitleProperty),
        };
        var titles = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { titleText, subtitleText },
        };
        Grid.SetColumn(titles, TitleColumn);
        searchHost = ScaffoldParts.Slot(SearchProperty, "universal-page-search");
        searchHost.VerticalAlignment = VerticalAlignment.Center;
        actionsHost = ScaffoldParts.Slot(CommandBarProperty, "universal-page-actions");
        actionsHost.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(actionsHost, ActionsColumn);
        header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto,Auto"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            Classes = { "universal-page-header-layout" },
            Children = { navigationButton, leadingHost, titles, searchHost, actionsHost },
        };
        var heading = new Border { Child = header, Classes = { "universal-page-header" } };
        progress = new ProgressIndicator
        {
            IsIndeterminate = true,
            Height = ScaffoldParts.ProgressHeight,
            MinHeight = 0,
        };
        Grid.SetRow(progress, 1);
        bannerHost = ScaffoldParts.Slot(BannerProperty, "universal-page-banner");
        Grid.SetRow(bannerHost, BannerRow);
        filterHost = ScaffoldParts.Slot(FilterBarProperty, "universal-page-filter");
        Grid.SetRow(filterHost, FilterRow);
        bodyHost = ScaffoldParts.Slot(BodyProperty, "universal-page-body");
        bodyColumn = new ColumnDefinition(GridLength.Star);
        bodyFrame = new Grid { Classes = { "universal-page-body-frame" }, ColumnDefinitions = { bodyColumn } };
        bodyScroll = new ScrollViewer
        {
            Content = bodyFrame,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            IsVisible = false,
        };
        emptyHost = ScaffoldParts.Slot(EmptyContentProperty, "universal-page-empty");
        emptyHost.MaxWidth = EmptyWidth;
        emptyHost.HorizontalAlignment = HorizontalAlignment.Center;
        emptyHost.VerticalAlignment = VerticalAlignment.Center;
        emptyScroll = new ScrollViewer
        {
            Content = emptyHost,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            AllowAutoHide = false,
        };
        bodyInScroll = false;
        canvas = new Grid { Children = { bodyHost, bodyScroll, emptyScroll } };
        Grid.SetRow(canvas, BodyRow);
        return new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,2,Auto,Auto,*"),
            Classes = { "universal-page" },
            Children = { heading, progress, bannerHost, filterHost, canvas },
        };
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        ObserveChildVisibility(ref observedBanner, Banner);
        ObserveChildVisibility(ref observedFilter, FilterBar);
        SyncToggleHostRegistration();
        UpdateHeader();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        SyncToggleHostRegistration();
        UpdateHeader();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnregisterToggleHost();
        ObserveChildVisibility(ref observedBanner, null);
        ObserveChildVisibility(ref observedFilter, null);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BannerProperty)
            ObserveChildVisibility(ref observedBanner, Banner);
        else if (change.Property == FilterBarProperty)
            ObserveChildVisibility(ref observedFilter, FilterBar);
        else if (change.Property == ScaffoldParts.ToggleOwnerProperty || change.Property == IsVisibleProperty)
            SyncToggleHostRegistration();
        if (
            change.Property.OwnerType == typeof(PageScaffold)
            || change.Property == BoundsProperty
            || change.Property == ScaffoldParts.NavigationVisibleProperty
            || change.Property == ScaffoldParts.NavigationCommandProperty
            || change.Property == ScaffoldParts.NavigationIconProperty
            || change.Property == ScaffoldParts.NavigationLabelProperty
        )
            UpdateHeader();
    }

    private void SyncToggleHostRegistration()
    {
        var owner = IsVisible ? GetValue(ScaffoldParts.ToggleOwnerProperty) : null;
        if (ReferenceEquals(owner, registeredToggleOwner))
            return;
        UnregisterToggleHost();
        if (owner is not null)
        {
            registeredToggleOwner = owner;
            owner.RegisterPageToggleHost(this);
        }
    }

    private void UnregisterToggleHost()
    {
        if (registeredToggleOwner is not null)
        {
            registeredToggleOwner.UnregisterPageToggleHost(this);
            registeredToggleOwner = null;
        }
    }

    private void ObserveChildVisibility(ref Control? field, Control? next)
    {
        if (ReferenceEquals(field, next))
            return;
        if (field is not null)
            field.PropertyChanged -= ChildVisibilityChanged;
        field = next;
        if (field is not null)
            field.PropertyChanged += ChildVisibilityChanged;
    }

    private void ChildVisibilityChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty)
            UpdateHeader();
    }

    private void UpdateHeader()
    {
        if (header is null || searchHost is null || bodyHost is null || navigationButton is null)
            return;
        var wrapThreshold = CommandBar is not null ? InlineSearchWithActionsWidth : InlineSearchOnlyWidth;
        var searchOnSecondRow = Search is not null && Bounds.Width < wrapThreshold;
        Grid.SetRow(searchHost, searchOnSecondRow ? 1 : 0);
        Grid.SetColumn(searchHost, searchOnSecondRow ? 0 : SearchColumn);
        Grid.SetColumnSpan(searchHost, searchOnSecondRow ? HeaderColumns : 1);
        searchHost.Width = searchOnSecondRow ? double.NaN : SearchWidth;
        searchHost.IsVisible = Search is not null;
        navigationButton.IsVisible = GetValue(ScaffoldParts.NavigationVisibleProperty);
        navigationButton.Command = GetValue(ScaffoldParts.NavigationCommandProperty);
        navigationButton.Icon = GetValue(ScaffoldParts.NavigationIconProperty);
        var navLabel = GetValue(ScaffoldParts.NavigationLabelProperty);
        AutomationProperties.SetName(navigationButton, navLabel);
        ToolTip.SetTip(navigationButton, navLabel);
        leadingHost!.IsVisible = HeaderLeading is not null;
        actionsHost!.IsVisible = CommandBar is not null;
        actionsHost.MaxWidth =
            Bounds.Width > 0 && Bounds.Width < CompactActionsCapWidth
                ? Math.Max(Bounds.Width * CompactActionsRatio, MinCompactActionsWidth)
                : double.PositiveInfinity;
        filterHost!.IsVisible = FilterBar is { IsVisible: true };
        bannerHost!.IsVisible = Banner is { IsVisible: true };
        titleText!.IsVisible = !string.IsNullOrEmpty(Title);
        subtitleText!.IsVisible = !string.IsNullOrEmpty(Subtitle);
        progress!.IsVisible = IsBusy;
        UpdateBodyLayout();
        emptyHost!.IsVisible = IsEmpty;
        emptyScroll!.IsVisible = IsEmpty;
    }

    private void UpdateBodyLayout()
    {
        var layout = BodyLayout;
        var scrollable = layout is PageBodyLayout.Scrollable or PageBodyLayout.Form or PageBodyLayout.Reading;
        if (scrollable != bodyInScroll)
        {
            if (scrollable)
            {
                canvas!.Children.Remove(bodyHost!);
                bodyFrame!.Children.Add(bodyHost!);
            }
            else
            {
                bodyFrame!.Children.Remove(bodyHost!);
                canvas!.Children.Insert(0, bodyHost!);
            }
            bodyInScroll = scrollable;
        }
        var maxWidth = double.IsFinite(BodyMaxWidth) && BodyMaxWidth > 0 ? BodyMaxWidth : DefaultBoundedBodyWidth;
        bodyColumn!.MaxWidth = layout == PageBodyLayout.Form ? maxWidth : double.PositiveInfinity;
        bodyHost!.MaxWidth = layout == PageBodyLayout.Reading ? maxWidth : double.PositiveInfinity;
        bodyHost.HorizontalAlignment = HorizontalAlignment.Stretch;
        bodyHost.Classes.Set("padded", layout == PageBodyLayout.Padded);
        bodyHost.IsVisible = !IsEmpty;
        bodyScroll!.IsVisible = scrollable && !IsEmpty;
    }
}
