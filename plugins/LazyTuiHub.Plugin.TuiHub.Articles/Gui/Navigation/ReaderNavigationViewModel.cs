using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
    IDesktopPlatformService platform,
    IToastService toasts,
    RunDesktopOperation run,
    ILogger logger,
    Action<FeedItemModel> onScopeSelected,
    Action<FeedItemModel?> onOpenSubscription,
    Action<string> onRefreshSource,
    Action onCatalogChanged
) : DesktopViewModel(run, logger)
{
    private const int AllViewIndex = 2;
    private bool suppressingSelection;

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
        suppressingSelection = true;
        try
        {
            SyncSources(catalog.Sources, counts);
            OnPropertyChanged(nameof(HasSubscriptions));
            OnPropertyChanged(nameof(UnreadCount));
            var selected = selectedSourceName ?? (previous.Kind == ReaderScopeKind.Source ? previous.Name : null);
            if (
                Sources.FirstOrDefault(item => string.Equals(item.Name, selected, StringComparison.Ordinal)) is { } feed
            )
            {
                SelectedSmartView = null;
                SelectedSource = feed;
            }
            else if (SelectedSmartView is null)
            {
                SelectedSource = null;
                SelectedSmartView = SmartViews[UnreadCount > 0 ? 0 : AllViewIndex];
            }
        }
        finally
        {
            suppressingSelection = false;
        }
    }

    private void SyncSources(IReadOnlyList<ArticleSource> latest, Dictionary<string, ArticleSourceCount> counts)
    {
        var active = latest.Select(item => item.Name).ToHashSet(StringComparer.Ordinal);
        for (var i = Sources.Count - 1; i >= 0; i--)
        {
            if (!active.Contains(Sources[i].Name))
                Sources.RemoveAt(i);
        }
        for (var i = 0; i < latest.Count; i++)
        {
            var source = latest[i];
            var unread = counts.GetValueOrDefault(source.Name)?.UnreadCount ?? 0;
            var existingIndex = -1;
            for (var j = i; j < Sources.Count; j++)
            {
                if (string.Equals(Sources[j].Name, source.Name, StringComparison.Ordinal))
                {
                    existingIndex = j;
                    break;
                }
            }
            if (existingIndex >= 0)
            {
                Sources[existingIndex].Update(source, unread);
                if (existingIndex != i)
                    Sources.Move(existingIndex, i);
            }
            else
            {
                Sources.Insert(
                    i,
                    new(source.Name, source.Title, ReaderScopeKind.Source, source) { UnreadCount = unread }
                );
            }
        }
    }

    public void SelectAll() => SelectedSmartView = SmartViews[AllViewIndex];

    public void FlagRefresh(string source, bool failed)
    {
        if (Sources.FirstOrDefault(item => string.Equals(item.Name, source, StringComparison.Ordinal)) is { } item)
            item.RefreshFailed = failed;
    }

    partial void OnSelectedSmartViewChanged(FeedItemModel? value)
    {
        if (suppressingSelection || value is null)
            return;
        SelectedSource = null;
        onScopeSelected(value);
    }

    partial void OnSelectedSourceChanged(FeedItemModel? value)
    {
        if (suppressingSelection || value is null)
            return;
        SelectedSmartView = null;
        onScopeSelected(value);
    }

    [RelayCommand]
    private void AddSubscription() => onOpenSubscription(null);

    [RelayCommand]
    private void Rename(FeedItemModel source) => onOpenSubscription(source);

    [RelayCommand]
    private void RefreshFeed(FeedItemModel source) => onRefreshSource(source.Name);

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
            onCatalogChanged();
            toasts.Show("Subscription removed. Collected articles stay in your library.");
        });
}
