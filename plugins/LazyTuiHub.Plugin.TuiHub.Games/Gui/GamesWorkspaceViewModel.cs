using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GamesWorkspaceViewModel : DesktopViewModel, IWorkspaceViewModel
{
    private readonly GameOperations games;
    private readonly IDesktopNavigationService navigationService;
    private readonly GamesWorkspaceContext context;
    private IReadOnlyList<GameShelfItem> all = [];
    private IReadOnlyList<GameShelfItem> currentOriginShelf = [];
    private IReadOnlyList<GameOrigin> origins = [];
    private IReadOnlyDictionary<string, int> originCounts = new Dictionary<string, int>(StringComparer.Ordinal);
    private string scope = "All";
    private GameOrigin? source;
    private bool managingSources;
    private string? pendingSelection;

    public GamesWorkspaceViewModel(
        GameOperations games,
        RunDesktopOperation run,
        IToastService toasts,
        IDesktopPlatformService platform,
        IDesktopNavigationService navigation,
        IDesktopConfirmationService confirmations,
        IDesktopWorkspaceNotifications notifications
    )
        : base(run)
    {
        this.games = games;
        navigationService = navigation;
        context = new(games, toasts, platform, confirmations, notifications, run, RefreshViewAsync, CompleteDrawer);
        Navigation = new(games.CanViewSources, Browse, ShowSources);
        Shelf = new(games.CanAdd, games.CanViewSources, SelectAsync, AddGame, ShowSources);
        Sources = new(context, BrowseSource, ConnectAccount, ScanFolderAsync);
        content = Shelf;
    }

    public GamesNavigationViewModel Navigation { get; }
    public GamesShelfViewModel Shelf { get; }
    public GameSourcesViewModel Sources { get; }

    [ObservableProperty]
    private object content;

    [ObservableProperty]
    private GameInspectorViewModel? inspector;

    [ObservableProperty]
    private bool isInspectorOpen;

    [ObservableProperty]
    private bool isDrawerOpen;

    [ObservableProperty]
    private GameDrawerViewModel? activeDrawer;

    partial void OnIsDrawerOpenChanged(bool value)
    {
        Shelf.IsSearchTarget = !value;
        if (!value && ActiveDrawer is { IsBusy: false })
            ActiveDrawer = null;
    }

    public Task RefreshAsync(IReadOnlySet<string> changedGroups) =>
        changedGroups.Contains("games") || games.Platforms.Any(provider => changedGroups.Contains(provider.Id))
            ? LoadAsync()
            : Task.CompletedTask;

    public Task InitializeAsync() => LoadAsync();

    [RelayCommand]
    public Task LoadAsync() => ExecuteTrackedAsync(token => RefreshDataAsync(pendingSelection, token));

    private Task RefreshViewAsync(string? selectedGameId)
    {
        pendingSelection = selectedGameId ?? pendingSelection;
        return LoadAsync();
    }

    private async Task RefreshDataAsync(string? selectedGameId, CancellationToken token)
    {
        var activeOriginId = source?.Id;
        var activeInspectorId = selectedGameId ?? Inspector?.Game.Entry.Id;
        var snapshot = await Task.Run(
            () =>
            {
                var shelf = games.Shelf();
                var connections = games.CanViewSources ? games.Connections() : [];
                var counts = games.CanViewSources
                    ? games.ConnectionCounts()
                    : new Dictionary<string, int>(StringComparer.Ordinal);
                var matchedOrigin = activeOriginId is null
                    ? null
                    : connections.FirstOrDefault(origin => origin.Id.Equals(activeOriginId, StringComparison.Ordinal));
                var originShelf = matchedOrigin is null ? [] : games.Shelf(connection: matchedOrigin.Id);
                var detail =
                    activeInspectorId is not null
                    && shelf.Any(item => item.Id.Equals(activeInspectorId, StringComparison.Ordinal))
                        ? games.Show(activeInspectorId)
                        : null;
                return (shelf, connections, counts, matchedOrigin, originShelf, detail);
            },
            token
        );
        all = snapshot.shelf;
        origins = snapshot.connections;
        originCounts = snapshot.counts;
        source = snapshot.matchedOrigin;
        currentOriginShelf = snapshot.originShelf;
        if (
            selectedGameId is not null
            && (
                managingSources
                || !GameOperations
                    .FilterShelf(
                        source is null ? all : currentOriginShelf,
                        Shelf.Search,
                        Shelf.Category?.Value,
                        Shelf.Provider?.Value,
                        scope
                    )
                    .Any(game => game.Id.Equals(selectedGameId, StringComparison.Ordinal))
            )
        )
        {
            source = null;
            currentOriginShelf = [];
            scope = "All";
            managingSources = false;
            Content = Shelf;
            Shelf.ClearSearchAndFilters();
        }
        Navigation.SetData(all, origins, originCounts, scope, source?.Id, managingSources);
        UpdateShelf();
        Sources.SetData(origins);
        if (snapshot.detail is { } detail)
            SetInspector(detail, selectedGameId is not null || IsInspectorOpen);
        pendingSelection = null;
    }

    private void UpdateNavigation() => Navigation.Select(scope, source?.Id, managingSources);

    private void UpdateShelf()
    {
        string heading;
        if (source is not null)
            heading = GameNames.OriginTitle(source);
        else
            heading = scope is "All" ? "All games" : scope;
        Shelf.SetData(source is null ? all : currentOriginShelf, all, heading, scope, Inspector?.Game.Entry.Id);
    }

    private void Browse(GameNavigationItemViewModel item) => _ = BrowseAsync(item);

    private Task BrowseAsync(GameNavigationItemViewModel item) =>
        ExecuteTrackedAsync(async token =>
        {
            source = item.Origin;
            scope = item.Scope;
            managingSources = false;
            IsInspectorOpen = false;
            Content = Shelf;
            currentOriginShelf = source is null ? [] : await Task.Run(() => games.Shelf(connection: source.Id), token);
            Shelf.ClearSearchAndFilters();
            UpdateNavigation();
            UpdateShelf();
        });

    private void BrowseSource(GameOrigin origin) =>
        Browse(new(GameNames.OriginTitle(origin), origin.Label, "All", origin, 0));

    private void ShowSources()
    {
        managingSources = true;
        IsInspectorOpen = false;
        Content = Sources;
        UpdateNavigation();
    }

    private Task SelectAsync(string id) =>
        ExecuteTrackedAsync(async token =>
        {
            var detail = await Task.Run(() => games.Show(id), token);
            SetInspector(detail, true);
        });

    private void SetInspector(GameDetails game, bool open)
    {
        Inspector = new(
            context,
            game,
            navigationService,
            () => OpenDrawer(new EditGameInfoDrawerViewModel(context, game)),
            () => IdentifyAsync(game),
            entry => OpenDrawer(new ReassignEntryDrawerViewModel(context, game, entry, all))
        );
        Shelf.Select(game.Entry.Id);
        IsInspectorOpen = open && !managingSources;
    }

    private async Task IdentifyAsync(GameDetails game)
    {
        var drawer = new IdentifyGameDrawerViewModel(context, game);
        OpenDrawer(drawer);
        await drawer.LoadCommand.ExecuteAsync(null);
    }

    private void AddGame() => OpenDrawer(new AddGameDrawerViewModel(context));

    private void ConnectAccount(GameAccountProvider provider) =>
        OpenDrawer(new ConnectAccountDrawerViewModel(context, provider));

    private async Task ScanFolderAsync(GameOrigin? origin)
    {
        var drawer = new ScanFolderDrawerViewModel(context, origin?.Provider, origin?.CurrentDevicePath);
        OpenDrawer(drawer);
        if (origin is not null)
            await drawer.SubmitCommand.ExecuteAsync(null);
    }

    private void OpenDrawer(GameDrawerViewModel drawer)
    {
        ActiveDrawer = drawer;
        IsDrawerOpen = true;
    }

    [RelayCommand]
    private void CloseDrawer()
    {
        if (ActiveDrawer?.IsBusy == true)
            return;
        CompleteDrawer();
    }

    private void CompleteDrawer()
    {
        IsDrawerOpen = false;
        ActiveDrawer = null;
    }
}
