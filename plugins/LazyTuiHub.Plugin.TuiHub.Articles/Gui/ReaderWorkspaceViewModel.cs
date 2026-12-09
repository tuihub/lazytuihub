using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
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
    private readonly IMessenger messenger = new WeakReferenceMessenger();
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
            messenger,
            platform,
            toasts,
            run,
            logs.CreateLogger<ReaderNavigationViewModel>()
        );
        Feed = new(
            articles,
            Navigation,
            messenger,
            RefreshSourceCommand,
            run,
            logs.CreateLogger<ArticleListViewModel>()
        );
        messenger.Register(Feed);
        Detail = new(articles, platform, toasts, messenger, run, logs.CreateLogger<ArticleDetailViewModel>());
        messenger.Register<ReaderScopeChanged>(this, (recipient, message) =>
            ((ReaderWorkspaceViewModel)recipient).SelectScopeCommand.Execute(message.Scope)
        );
        messenger.Register<ReaderSmartViewRequested>(this, (recipient, message) =>
            ((ReaderWorkspaceViewModel)recipient).Navigation.SelectedSmartView = (
                (ReaderWorkspaceViewModel)recipient
            ).Navigation.SmartViews.Single(view => view.Kind == message.Kind)
        );
        messenger.Register<ReaderRefreshRequested>(this, (recipient, message) =>
            ((ReaderWorkspaceViewModel)recipient).RefreshSourceCommand.Execute(message.Source)
        );
        messenger.Register<SubscriptionFormRequested>(this, (recipient, message) =>
            ((ReaderWorkspaceViewModel)recipient).OpenSubscription(message.Source)
        );
        messenger.Register<SubscriptionFormClosed>(this, (recipient, message) =>
        {
            var model = (ReaderWorkspaceViewModel)recipient;
            if (ReferenceEquals(model.ActiveDrawer, message.Form))
                model.IsDrawerOpen = false;
        });
        messenger.Register<SubscriptionSaved>(this, (recipient, message) =>
            ((ReaderWorkspaceViewModel)recipient).SubscriptionSavedCommand.Execute(message)
        );
        messenger.Register<ReaderCatalogChanged>(this, (recipient, message) =>
            ((ReaderWorkspaceViewModel)recipient).RefreshCatalogCommand.Execute(message.SelectSource)
        );
        messenger.Register<ArticleSelected>(this, (recipient, message) =>
        {
            if (message.Article is null)
                ((ReaderWorkspaceViewModel)recipient).IsInspectorOpen = false;
        });
        messenger.Register<ArticleActivated>(this, (recipient, message) =>
        {
            var model = (ReaderWorkspaceViewModel)recipient;
            model.Feed.SelectedArticle = message.Article;
            model.IsInspectorOpen = true;
        });
    }

    public ReaderNavigationViewModel Navigation { get; }
    public ArticleListViewModel Feed { get; }
    public ArticleDetailViewModel Detail { get; }

    [ObservableProperty]
    private bool isInspectorOpen;

    [ObservableProperty]
    private bool isDrawerOpen;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsDrawerBusy))]
    private SubscriptionFormViewModel? activeDrawer;
    public bool IsDrawerBusy => ActiveDrawer?.IsBusy == true;

    public Task InitializeAsync() =>
        initialization ??= ExecuteTrackedAsync(async token =>
        {
            await Navigation.LoadAsync(null, token);
            await (SelectScopeCommand.ExecutionTask ?? SelectScopeAsync(Navigation.SelectedScope));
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
        if (!value && ActiveDrawer is { } drawer)
        {
            drawer.PropertyChanged -= DrawerStateChanged;
            ActiveDrawer = null;
        }
    }

    private void DrawerStateChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DesktopViewModel.IsBusy))
            OnPropertyChanged(nameof(IsDrawerBusy));
    }

    [RelayCommand]
    private void OpenSubscription(FeedItemModel? source)
    {
        if (sources is null || (source is null ? !Navigation.CanSubscribe : !source.CanManage))
            return;
        ActiveDrawer = new(sources, messenger, run, logs.CreateLogger<SubscriptionFormViewModel>(), source);
        ActiveDrawer.PropertyChanged += DrawerStateChanged;
        IsDrawerOpen = true;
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
    private Task SubscriptionSavedAsync(SubscriptionSaved message) =>
        ExecuteTrackedAsync(async token =>
        {
            IsDrawerOpen = false;
            await Navigation.LoadAsync(message.IsNew ? message.Source : null, token);
            if (SelectScopeCommand.ExecutionTask is { } selection)
                await selection;
            if (message.IsNew)
            {
                await RefreshSourceCommand.ExecuteAsync(message.Source);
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
