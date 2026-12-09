using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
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
    private const double HeaderWrapWidth = 560;
    private const double SearchWidth = 260;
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
    private ProgressBar? progress;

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
        actionsHost = ScaffoldParts.Slot(CommandBarProperty, "universal-page-actions");
        Grid.SetColumn(actionsHost, ActionsColumn);
        header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto,Auto"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            Classes = { "universal-page-header-layout" },
            Children = { navigationButton, leadingHost, titles, searchHost, actionsHost },
        };
        var heading = new Border { Child = header, Classes = { "universal-page-header" } };
        progress = new ProgressBar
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
        UpdateHeader();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        UpdateHeader();
    }

    private void UpdateHeader()
    {
        if (header is null || searchHost is null || bodyHost is null || navigationButton is null)
            return;
        var searchOnSecondRow = Bounds.Width < HeaderWrapWidth && Search is not null && CommandBar is not null;
        Grid.SetRow(searchHost, searchOnSecondRow ? 1 : 0);
        Grid.SetColumn(searchHost, searchOnSecondRow ? 0 : SearchColumn);
        Grid.SetColumnSpan(searchHost, searchOnSecondRow ? HeaderColumns : 1);
        searchHost.Width = searchOnSecondRow ? double.NaN : SearchWidth;
        searchHost.IsVisible = Search is not null;
        navigationButton.IsVisible = GetValue(ScaffoldContext.NavigationVisibleProperty);
        navigationButton.Command = GetValue(ScaffoldContext.NavigationCommandProperty);
        leadingHost!.IsVisible = HeaderLeading is not null;
        actionsHost!.IsVisible = CommandBar is not null;
        filterHost!.IsVisible = FilterBar is not null;
        bannerHost!.IsVisible = Banner is not null;
        titleText!.IsVisible = !string.IsNullOrEmpty(Title);
        subtitleText!.IsVisible = !string.IsNullOrEmpty(Subtitle);
        progress!.IsVisible = IsBusy;
        bodyHost.IsVisible = !IsEmpty;
        bodyHost.Classes.Set("padded", UseBodyPadding);
        emptyHost!.IsVisible = IsEmpty;
        emptyScroll!.IsVisible = IsEmpty;
    }
}
