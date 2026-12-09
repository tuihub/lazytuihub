using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Humanizer;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Navigation;
using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Sdk.Avalonia;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Feed;

internal sealed partial class ArticleListViewModel(
    ArticleOperations articles,
    ReaderNavigationViewModel navigation,
    IMessenger messenger,
    IAsyncRelayCommand refreshOperation,
    RunDesktopOperation run,
    ILogger logger
) : DesktopViewModel(run, logger), IRecipient<ArticleReadStateChanged>
{
    private const int SearchDebounceMilliseconds = 250;
    private FeedItemModel? scope;
    private string nextPage = string.Empty;
    public ReaderNavigationViewModel Navigation { get; } = navigation;
    public IAsyncRelayCommand RefreshOperation { get; } = refreshOperation;
    public bool IsEmpty => Items.Count == 0;
    public bool CanLoadMore => HasNextPage && !LoadMoreCommand.IsRunning && MoreError is null;

    public void Receive(ArticleReadStateChanged message)
    {
        if (Items.FirstOrDefault(item => item.HasName(message.Article.Name)) is { } item)
            item.Article = message.Article;
    }

    public ObservableCollection<ArticleCardModel> Items { get; } = [];
    public IReadOnlyList<string> ReadFilters { get; } = ["All", "Unread", "Read"];

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string readFilter = "All";

    [ObservableProperty]
    private ArticleCardModel? selectedArticle;

    [ObservableProperty]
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
    private string? moreError;
    public bool NoSubscriptions =>
        Navigation.IsLibraryEmpty && Navigation.Sources.Count == 0 && string.IsNullOrWhiteSpace(SearchText);
    public string EmptyTitle => NoSubscriptions ? "No subscriptions yet" : "No matching articles";
    public string EmptyDescription =>
        NoSubscriptions
            ? "Follow your favorite blogs, news sites, or game updates via RSS or Atom."
            : "Try another search or clear the current filters.";

    public Task SetScopeAsync(FeedItemModel value)
    {
        scope = value;
        Title = value.Title;
        ShowReadFilter = value.Kind != ReaderScopeKind.Unread;
        return ReloadAsync();
    }

    partial void OnSelectedArticleChanged(ArticleCardModel? oldValue, ArticleCardModel? newValue)
    {
        messenger.Send(new ArticleSelected(newValue));
        if (oldValue is { IsUnread: false } && IsUnreadScope && !ReferenceEquals(oldValue, newValue))
            Items.Remove(oldValue);
        OnPropertyChanged(nameof(IsEmpty));
    }

    private bool IsUnreadScope => scope?.Kind == ReaderScopeKind.Unread || ReadFilter is "Unread";

    partial void OnSearchTextChanged(string value)
    {
        SearchCommand.Cancel();
        SearchCommand.Execute(null);
    }

    partial void OnReadFilterChanged(string value) => ReloadCommand.Execute(null);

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
        await ExecuteTrackedAsync(token => LoadAsync(true, token));
        MoreError = ErrorMessage;
        ClearError();
    }

    [RelayCommand]
    private void Refresh() =>
        messenger.Send(new ReaderRefreshRequested(scope?.Kind == ReaderScopeKind.Source ? scope.Name : null));

    [RelayCommand]
    private void AddSubscription() => messenger.Send(new SubscriptionFormRequested());

    [RelayCommand]
    private void ClearFilters()
    {
        SearchText = string.Empty;
        ReadFilter = "All";
        messenger.Send(new ReaderSmartViewRequested(ReaderScopeKind.All));
    }

    [RelayCommand]
    private Task MarkVisibleReadAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            foreach (var item in Items.Where(item => item.IsUnread && item.Article.CanChangeReadState).ToArray())
            {
                var updated = await articles.Read(item.Article.Name, token);
                messenger.Send(new ArticleReadStateChanged(updated));
            }
            if (IsUnreadScope)
                foreach (var item in Items.Where(item => !item.IsUnread && item != SelectedArticle).ToArray())
                    Items.Remove(item);
            OnPropertyChanged(nameof(IsEmpty));
            messenger.Send(new ReaderCatalogChanged());
        });

    private async Task LoadAsync(bool append, CancellationToken token)
    {
        var query = ReaderQueries.ForScope(scope, ReadFilter, SearchText);
        var page = await articles.List(token, query.Source, query.Filter, pageToken: append ? nextPage : string.Empty);
        if (query != ReaderQueries.ForScope(scope, ReadFilter, SearchText))
            return;
        var selected = SelectedArticle?.Article.Name;
        if (!append)
        {
            MoreError = null;
            Items.Clear();
        }
        foreach (var article in page.Articles.Where(article => !Items.Any(item => item.HasName(article.Name))))
            Items.Add(new(article, Navigation.SourceTitle(article), messenger));
        nextPage = page.NextPageToken;
        HasNextPage = nextPage.Length > 0;
        OnPropertyChanged(nameof(IsEmpty));
        Subtitle =
            "article".ToQuantity(HasNextPage ? Items.Count : page.TotalSize) + (HasNextPage ? " loaded" : string.Empty);
        if (!append)
            SelectedArticle = Items.FirstOrDefault(item => item.HasName(selected));
        OnPropertyChanged(nameof(NoSubscriptions));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyDescription));
    }
}
