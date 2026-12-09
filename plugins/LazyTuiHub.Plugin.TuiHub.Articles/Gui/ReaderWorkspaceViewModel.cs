using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Api.Articles.V1;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Feed;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Navigation;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Subscriptions;
using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop;

internal sealed partial class ReaderWorkspaceViewModel : DesktopViewModel, IWorkspaceViewModel
{
    private readonly IArticleSources? sources;
    private readonly RunDesktopOperation run;
    private readonly ILoggerFactory logs;
    private Task? initialization;
    private FeedItemModel? currentScope;

    public ReaderWorkspaceViewModel(
        ArticleOperations articles,
        RunDesktopOperation run,
        ILoggerFactory logs,
        IDesktopPlatformService platform,
        IToastService toasts,
        IArticleSources? sources = null
    )
        : base(run, logs.CreateLogger<ReaderWorkspaceViewModel>())
    {
        this.sources = sources;
        this.run = run;
        this.logs = logs;
        Navigation = new(
            articles,
            sources,
            platform,
            toasts,
            run,
            logs.CreateLogger<ReaderNavigationViewModel>(),
            scope => SelectScopeCommand.Execute(scope),
            OpenSubscription,
            source => RefreshSourceCommand.Execute(source),
            () => RefreshCatalogCommand.Execute(null)
        );
        Feed = new(
            articles,
            Navigation,
            RefreshSourceCommand,
            run,
            logs.CreateLogger<ArticleListViewModel>(),
            OnArticleSelected,
            OnArticleActivated,
            source => RefreshSourceCommand.Execute(source),
            () => OpenSubscription(null),
            OnArticleReadStateChanged,
            () => RefreshCatalogCommand.Execute(null)
        );
        Detail = new(
            articles,
            platform,
            toasts,
            run,
            logs.CreateLogger<ArticleDetailViewModel>(),
            OnArticleReadStateChanged,
            () => RefreshCatalogCommand.Execute(null)
        );
    }

    public ReaderNavigationViewModel Navigation { get; }
    public ArticleListViewModel Feed { get; }
    public ArticleDetailViewModel Detail { get; }

    [ObservableProperty]
    private bool isInspectorOpen;

    [ObservableProperty]
    private bool isDrawerOpen;

    [ObservableProperty]
    private SubscriptionFormViewModel? activeDrawer;

    public Task InitializeAsync() =>
        initialization ??= ExecuteTrackedAsync(async token =>
        {
            await Navigation.LoadAsync(null, token);
            await SelectScopeAsync(Navigation.SelectedScope);
        });

    public Task RefreshAsync(IReadOnlySet<string> changedGroups) =>
        changedGroups.Contains("articles") || changedGroups.Contains("rss")
            ? ExecuteTrackedAsync(async token =>
            {
                await Navigation.LoadAsync(null, token);
                await Feed.ReloadCommand.ExecuteAsync(null);
            })
            : Task.CompletedTask;

    partial void OnIsDrawerOpenChanged(bool value)
    {
        if (!value)
            ActiveDrawer = null;
    }

    [RelayCommand]
    private void CloseDrawer()
    {
        if (ActiveDrawer?.IsBusy != true)
            IsDrawerOpen = false;
    }

    [RelayCommand]
    private void OpenSubscription(FeedItemModel? source)
    {
        if (sources is null || (source is null ? !Navigation.CanSubscribe : !source.CanManage))
            return;
        ActiveDrawer = new(
            sources,
            run,
            logs.CreateLogger<SubscriptionFormViewModel>(),
            (savedSource, isNew) => SubscriptionSavedCommand.ExecuteAsync((savedSource, isNew)),
            CloseDrawer,
            source
        );
        IsDrawerOpen = true;
    }

    private void OnArticleSelected(ArticleCardModel? article)
    {
        Detail.Select(article);
        if (article is null)
            IsInspectorOpen = false;
    }

    private void OnArticleActivated(ArticleCardModel article)
    {
        Feed.SelectedArticle = article;
        IsInspectorOpen = true;
    }

    private void OnArticleReadStateChanged(Article updated)
    {
        Feed.ApplyReadState(updated);
        Detail.ApplyReadState(updated);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task SelectScopeAsync(FeedItemModel scope)
    {
        if (currentScope?.Kind == scope.Kind && string.Equals(currentScope.Name, scope.Name, StringComparison.Ordinal))
        {
            Feed.Title = scope.Title;
            return Task.CompletedTask;
        }
        currentScope = scope;
        return Feed.SetScopeAsync(scope);
    }

    [RelayCommand]
    private Task RefreshCatalogAsync(string? source) =>
        ExecuteTrackedAsync(token => Navigation.LoadAsync(source, token));

    [RelayCommand]
    private Task SubscriptionSavedAsync((string Source, bool IsNew) saved) =>
        ExecuteTrackedAsync(async token =>
        {
            IsDrawerOpen = false;
            await Navigation.LoadAsync(saved.IsNew ? saved.Source : null, token);
            await SelectScopeAsync(Navigation.SelectedScope);
            if (saved.IsNew)
            {
                await RefreshSourceCommand.ExecuteAsync(saved.Source);
                Feed.SelectedArticle = Feed.Items.FirstOrDefault();
                Feed.SelectedArticle?.OpenCommand.Execute(null);
            }
            else
                await Feed.ReloadCommand.ExecuteAsync(null);
        });

    [RelayCommand]
    private Task RefreshSourceAsync(string? source) =>
        ExecuteTrackedAsync(token => RefreshSourceCoreAsync(source, token));

    private async Task RefreshSourceCoreAsync(string? source, CancellationToken token)
    {
        Feed.RefreshError = null;
        var failures = new List<string>();
        foreach (
            var feed in Navigation
                .Sources.Where(item =>
                    item.CanManage && (source is null || string.Equals(item.Name, source, StringComparison.Ordinal))
                )
                .ToArray()
        )
        {
            try
            {
                if (sources is not null)
                    await sources.RefreshAsync(feed.Name, token);
                Navigation.FlagRefresh(feed.Name, false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                Navigation.FlagRefresh(feed.Name, true);
                failures.Add($"{feed.Title}: {error.GetBaseException().Message}");
            }
        }
        await Navigation.LoadAsync(null, token);
        await Feed.ReloadCommand.ExecuteAsync(null);
        Feed.RefreshError = failures.Count > 0 ? string.Join(Environment.NewLine, failures) : null;
    }
}
