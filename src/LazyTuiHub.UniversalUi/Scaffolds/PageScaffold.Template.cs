using Avalonia;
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
    private Grid? header;
    private Button? navigationButton;
    private ContentControl? leadingHost;
    private ContentControl? searchHost;
    private ContentControl? actionsHost;
    private ContentControl? filterHost;
    private ContentControl? bannerHost;
    private ContentControl? bodyHost;
    private ContentControl? emptyHost;
    private ScrollViewer? emptyScroll;
    private TextBlock? titleText;
    private TextBlock? subtitleText;
    private ProgressIndicator? progress;
    private Control? observedBanner;
    private Control? observedFilter;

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
        var canvas = new Grid { Children = { bodyHost, emptyScroll } };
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
        UpdateHeader();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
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
        if (
            change.Property.OwnerType == typeof(PageScaffold)
            || change.Property == BoundsProperty
            || change.Property == ScaffoldParts.NavigationVisibleProperty
            || change.Property == ScaffoldParts.NavigationCommandProperty
        )
            UpdateHeader();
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
        leadingHost!.IsVisible = HeaderLeading is not null;
        actionsHost!.IsVisible = CommandBar is not null;
        filterHost!.IsVisible = FilterBar is { IsVisible: true };
        bannerHost!.IsVisible = Banner is { IsVisible: true };
        titleText!.IsVisible = !string.IsNullOrEmpty(Title);
        subtitleText!.IsVisible = !string.IsNullOrEmpty(Subtitle);
        progress!.IsVisible = IsBusy;
        bodyHost.IsVisible = !IsEmpty;
        bodyHost.Classes.Set("padded", UseBodyPadding);
        emptyHost!.IsVisible = IsEmpty;
        emptyScroll!.IsVisible = IsEmpty;
    }
}
