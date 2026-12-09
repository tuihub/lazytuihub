using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Humanizer;
using LazyTuiHub.Api.Articles.V1;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Navigation;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;
using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Sdk.Avalonia;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Feed;

internal sealed partial class ArticleListViewModel(
    ArticleOperations articles,
    ReaderNavigationViewModel navigation,
    IAsyncRelayCommand refreshOperation,
    RunDesktopOperation run,
    ILogger logger,
    Action<ArticleCardModel?> onSelected,
    Action<ArticleCardModel> onActivated,
    Action<string?> onRefreshRequested,
    Action onAddSubscription,
    Action<Article> onReadStateChanged,
    Action onCatalogChanged
) : DesktopViewModel(run, logger)
{
    private const int SearchDebounceMilliseconds = 250;
    private FeedItemModel? scope;
    private string nextPage = string.Empty;
    private bool suppressingReload;

    public ReaderNavigationViewModel Navigation { get; } = navigation;
    public IAsyncRelayCommand RefreshOperation { get; } = refreshOperation;
    public bool IsEmpty => Items.Count == 0;
    public bool CanLoadMore => HasNextPage && !LoadMoreCommand.IsRunning && MoreError is null;
    public ObservableCollection<ArticleCardModel> Items { get; } = [];
    public IReadOnlyList<string> ReadFilters { get; } = ["All", "Unread", "Read"];

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string readFilter = "All";

    [ObservableProperty]
    private ArticleCardModel? selectedArticle;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLoadMore))]
    private bool hasNextPage;

    [ObservableProperty]
    private string title = "Articles";

    [ObservableProperty]
    private string subtitle = string.Empty;

    [ObservableProperty]
    private bool showReadFilter = true;

    [ObservableProperty]
    private string? refreshError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLoadMore))]
    private string? moreError;

    public bool NoSubscriptions =>
        Navigation.IsLibraryEmpty && Navigation.Sources.Count == 0 && string.IsNullOrWhiteSpace(SearchText);
    public bool ShowAddSubscriptionAction => NoSubscriptions && Navigation.CanSubscribe;
    public string EmptyTitle => NoSubscriptions ? "No subscriptions yet" : "No matching articles";
    public string EmptyDescription =>
        NoSubscriptions
            ? "Follow your favorite blogs, news sites, or game updates via RSS or Atom."
            : "Try another search or clear the current filters.";

    public void ApplyReadState(Article updated)
    {
        if (Items.FirstOrDefault(item => item.HasName(updated.Name)) is { } item)
            item.Article = updated;
    }

    public Task SetScopeAsync(FeedItemModel value)
    {
        scope = value;
        Title = value.Title;
        ShowReadFilter = value.Kind != ReaderScopeKind.Unread;
        return ReloadAsync();
    }

    partial void OnSelectedArticleChanged(ArticleCardModel? oldValue, ArticleCardModel? newValue)
    {
        onSelected(newValue);
        if (oldValue is { IsUnread: false } && IsUnreadScope && !ReferenceEquals(oldValue, newValue))
            Items.Remove(oldValue);
        OnPropertyChanged(nameof(IsEmpty));
    }

    private bool IsUnreadScope => scope?.Kind == ReaderScopeKind.Unread || ReadFilter is "Unread";

    partial void OnSearchTextChanged(string value)
    {
        if (suppressingReload)
            return;
        SearchCommand.Cancel();
        SearchCommand.Execute(null);
    }

    partial void OnReadFilterChanged(string value)
    {
        if (!suppressingReload)
            ReloadCommand.Execute(null);
    }

    [RelayCommand(AllowConcurrentExecutions = true, IncludeCancelCommand = true)]
    private Task SearchAsync(CancellationToken token) =>
        ExecuteTrackedAsync(
            async inner =>
            {
                await Task.Delay(SearchDebounceMilliseconds, inner);
                await LoadAsync(false, inner);
            },
            token
        );

    [RelayCommand]
    private Task ReloadAsync() => ExecuteTrackedAsync(token => LoadAsync(false, token));

    [RelayCommand]
    private async Task LoadMoreAsync()
    {
        if (!HasNextPage)
            return;
        MoreError = null;
        OnPropertyChanged(nameof(CanLoadMore));
        await ExecuteTrackedAsync(token => LoadAsync(true, token));
        MoreError = ErrorMessage;
        ClearError();
        OnPropertyChanged(nameof(CanLoadMore));
    }

    [RelayCommand]
    private void Refresh() => onRefreshRequested(scope?.Kind == ReaderScopeKind.Source ? scope.Name : null);

    [RelayCommand]
    private void AddSubscription() => onAddSubscription();

    [RelayCommand]
    private Task ClearFiltersAsync()
    {
        SearchCommand.Cancel();
        suppressingReload = true;
        try
        {
            SearchText = string.Empty;
            ReadFilter = "All";
        }
        finally
        {
            suppressingReload = false;
        }
        return ReloadAsync();
    }

    [RelayCommand]
    private Task MarkVisibleReadAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            foreach (var item in Items.Where(item => item.IsUnread && item.Article.CanChangeReadState).ToArray())
            {
                var updated = await articles.Read(item.Article.Name, token);
                onReadStateChanged(updated);
            }
            if (IsUnreadScope)
                foreach (var item in Items.Where(item => !item.IsUnread && item != SelectedArticle).ToArray())
                    Items.Remove(item);
            OnPropertyChanged(nameof(IsEmpty));
            onCatalogChanged();
        });

    private async Task LoadAsync(bool append, CancellationToken token)
    {
        var query = ReaderQueries.ForScope(scope, ReadFilter, SearchText);
        var page = await articles.List(token, query.Source, query.Filter, pageToken: append ? nextPage : string.Empty);
        if (query != ReaderQueries.ForScope(scope, ReadFilter, SearchText))
            return;
        var sourceLookup = page
            .Articles.GroupBy(article => article.Source, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => Navigation.SourceTitle(group.First()), StringComparer.Ordinal);
        var cards = await Task.Run(
            () =>
                page
                    .Articles.Select(article =>
                    {
                        var titleText = HtmlArticleSanitizer.PlainText(article.Title);
                        return new ArticleCardModel(
                            article,
                            sourceLookup[article.Source],
                            titleText.Length > 0 ? titleText : "Untitled article",
                            HtmlArticleSanitizer.PlainText(article.Content),
                            onActivated
                        );
                    })
                    .ToArray(),
            token
        );
        if (query != ReaderQueries.ForScope(scope, ReadFilter, SearchText))
            return;
        var selected = SelectedArticle?.Article.Name;
        if (!append)
        {
            MoreError = null;
            Items.Clear();
        }
        var existing = Items.Select(item => item.Article.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var card in cards.Where(card => existing.Add(card.Article.Name)))
            Items.Add(card);
        nextPage = page.NextPageToken;
        HasNextPage = nextPage.Length > 0;
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CanLoadMore));
        var count = HasNextPage ? Items.Count : page.TotalSize;
        var suffix = HasNextPage ? " loaded" : string.Empty;
        Subtitle = scope?.Kind == ReaderScopeKind.Unread ? $"{count} unread" : "article".ToQuantity(count) + suffix;
        if (!append)
            SelectedArticle = Items.FirstOrDefault(item => item.HasName(selected));
        OnPropertyChanged(nameof(NoSubscriptions));
        OnPropertyChanged(nameof(ShowAddSubscriptionAction));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyDescription));
    }
}
