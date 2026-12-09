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
    private IReadOnlyList<GameOrigin> origins = [];
    private Dictionary<string, IReadOnlyList<GameShelfItem>> sourceGames = new(StringComparer.Ordinal);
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
        Shelf = new(games.CanAdd, games.CanViewSources, SelectAsync, AddGame, ShowSources, BrowseAll);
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
    public Task LoadAsync() => ExecuteTrackedAsync(_ => RefreshDataAsync(pendingSelection));

    private Task RefreshViewAsync(string? selectedGameId)
    {
        pendingSelection = selectedGameId ?? pendingSelection;
        return LoadAsync();
    }

    private Task RefreshDataAsync(string? selectedGameId)
    {
        all = games.Shelf();
        origins = games.CanViewSources ? games.Connections() : [];
        sourceGames = origins.ToDictionary(
            origin => origin.Id,
            origin => games.Shelf(connection: origin.Id),
            StringComparer.Ordinal
        );
        if (source is not null)
            source = origins.FirstOrDefault(origin => origin.Id.Equals(source.Id, StringComparison.Ordinal));
        if (
            selectedGameId is not null
            && (
                managingSources
                || !GameOperations
                    .FilterShelf(
                        source is null ? all : sourceGames[source.Id],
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
            scope = "All";
            managingSources = false;
            Content = Shelf;
            Shelf.ClearSearchAndFilters();
        }
        Navigation.SetData(all, origins, sourceGames, scope, source?.Id, managingSources);
        UpdateShelf();
        Sources.SetData(origins);
        if ((selectedGameId ?? Inspector?.Game.Entry.Id) is { } id)
            SetInspector(games.Show(id), selectedGameId is not null || IsInspectorOpen);
        pendingSelection = null;
        return Task.CompletedTask;
    }

    private void UpdateNavigation() => Navigation.Select(scope, source?.Id, managingSources);

    private void UpdateShelf()
    {
        var heading = scope is "All" ? "All games" : scope;
        if (source is not null)
            heading = (source.Local ? "Local" : LibraryText.Name(source.Provider)) + " · " + source.Label;
        Shelf.SetData(source is null ? all : sourceGames[source.Id], all, heading, scope, Inspector?.Game.Entry.Id);
    }

    private void Browse(GameNavigationItemViewModel item)
    {
        source = item.Origin;
        scope = item.Scope;
        managingSources = false;
        IsInspectorOpen = false;
        Content = Shelf;
        Shelf.ClearSearchAndFilters();
        UpdateNavigation();
        UpdateShelf();
    }

    private void BrowseAll() => Browse(new("All games", "All", null, 0, Browse));

    private void BrowseSource(GameOrigin origin) => Browse(new(origin.Label, "All", origin, 0, Browse));

    private void ShowSources()
    {
        managingSources = true;
        IsInspectorOpen = false;
        Content = Sources;
        UpdateNavigation();
    }

    private Task SelectAsync(string id) =>
        ExecuteTrackedAsync(_ =>
        {
            SetInspector(games.Show(id), true);
            return Task.CompletedTask;
        });

    private void SetInspector(GameDetails game, bool open)
    {
        Inspector = new(
            context,
            game,
            navigationService,
            () => OpenDrawer(new EditGameInfoDrawerViewModel(context, game)),
            () => IdentifyAsync(game),
            entry => OpenDrawer(new ReassignEntryDrawerViewModel(context, game, entry))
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
