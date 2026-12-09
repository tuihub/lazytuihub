using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using LazyTuiHub.Api.Articles.V1;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;
using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Navigation;

internal sealed partial class ReaderNavigationViewModel(
    ArticleOperations articles,
    IArticleSources? sources,
    IMessenger messenger,
    IDesktopPlatformService platform,
    IToastService toasts,
    RunDesktopOperation run,
    ILogger logger
) : DesktopViewModel(run, logger)
{
    private const int AllViewIndex = 2;
    public ObservableCollection<FeedItemModel> SmartViews { get; } =
    [
        new("unread", "Unread", ReaderScopeKind.Unread),
        new("today", "Today", ReaderScopeKind.Today),
        new("all", "All articles", ReaderScopeKind.All),
    ];
    public ObservableCollection<FeedItemModel> Sources { get; } = [];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSubscriptions))]
    private bool canSubscribe;

    [ObservableProperty]
    private bool isLibraryEmpty = true;

    [ObservableProperty]
    private FeedItemModel? selectedSmartView;

    [ObservableProperty]
    private FeedItemModel? selectedSource;
    public FeedItemModel SelectedScope => SelectedSource ?? SelectedSmartView ?? SmartViews[AllViewIndex];
    public bool HasSubscriptions => CanSubscribe || Sources.Count > 0;
    public int UnreadCount => SmartViews[0].UnreadCount;

    public string SourceTitle(Article article) =>
        Sources.FirstOrDefault(item => string.Equals(item.Name, article.Source, StringComparison.Ordinal))?.Title
        ?? HtmlArticleSanitizer.HttpUri(article.Uri)?.Host
        ?? article.Source;

    public async Task LoadAsync(string? selectedSourceName, CancellationToken token)
    {
        var summaryTask = articles.Summary(token);
        var todayTask = articles.List(token, filter: ReaderQueries.Today, pageSize: 1);
        var catalogTask = sources?.CatalogAsync(token) ?? Task.FromResult(new ArticleSourceCatalog([], false));
        await Task.WhenAll(summaryTask, todayTask, catalogTask);
        var catalog = await catalogTask;
        var summary = await summaryTask;
        var counts = summary.SourceCounts.ToDictionary(row => row.Source, StringComparer.Ordinal);
        CanSubscribe = catalog.CanSubscribe;
        IsLibraryEmpty = counts.Values.Sum(row => row.ArticleCount) == 0;
        SmartViews[0].UnreadCount = counts.Values.Sum(row => row.UnreadCount);
        SmartViews[1].UnreadCount = (await todayTask).TotalSize;
        var previous = SelectedScope;
        var failed = Sources
            .Where(item => item.RefreshFailed)
            .Select(item => item.Name)
            .ToHashSet(StringComparer.Ordinal);
        Sources.Clear();
        foreach (var source in catalog.Sources)
            Sources.Add(
                new(source.Name, source.Title, ReaderScopeKind.Source, source)
                {
                    UnreadCount = counts.GetValueOrDefault(source.Name)?.UnreadCount ?? 0,
                    RefreshFailed = failed.Contains(source.Name),
                }
            );
        OnPropertyChanged(nameof(HasSubscriptions));
        OnPropertyChanged(nameof(UnreadCount));
        var selected = selectedSourceName ?? (previous.Kind == ReaderScopeKind.Source ? previous.Name : null);
        if (Sources.FirstOrDefault(item => string.Equals(item.Name, selected, StringComparison.Ordinal)) is { } feed)
            SelectedSource = feed;
        else if (SelectedSmartView is null)
            SelectedSmartView = SmartViews[UnreadCount > 0 ? 0 : AllViewIndex];
    }

    public void SelectAll() => SelectedSmartView = SmartViews[AllViewIndex];

    public void FlagRefresh(string source, bool failed)
    {
        if (Sources.FirstOrDefault(item => string.Equals(item.Name, source, StringComparison.Ordinal)) is { } item)
            item.RefreshFailed = failed;
    }

    partial void OnSelectedSmartViewChanged(FeedItemModel? value)
    {
        if (value is null)
            return;
        SelectedSource = null;
        messenger.Send(new ReaderScopeChanged(value));
    }

    partial void OnSelectedSourceChanged(FeedItemModel? value)
    {
        if (value is null)
            return;
        SelectedSmartView = null;
        messenger.Send(new ReaderScopeChanged(value));
    }

    [RelayCommand]
    private void AddSubscription() => messenger.Send(new SubscriptionFormRequested());

    [RelayCommand]
    private void Rename(FeedItemModel source) => messenger.Send(new SubscriptionFormRequested(source));

    [RelayCommand]
    private void RefreshFeed(FeedItemModel source) => messenger.Send(new ReaderRefreshRequested(source.Name));

    [RelayCommand]
    private Task CopyUrlAsync(FeedItemModel source) =>
        ExecuteTrackedAsync(async _ =>
        {
            if (source.Source?.Uri is not { Length: > 0 } uri)
                return;
            await platform.SetClipboardTextAsync(uri);
            toasts.Show("Feed URL copied");
        });

    [RelayCommand]
    private Task UnsubscribeAsync(FeedItemModel source) =>
        ExecuteTrackedAsync(async token =>
        {
            if (sources is null || !source.CanManage)
                return;
            await sources.UnsubscribeAsync(source.Name, token);
            SelectAll();
            messenger.Send(new ReaderCatalogChanged());
            toasts.Show("Subscription removed. Collected articles stay in your library.");
        });
}
