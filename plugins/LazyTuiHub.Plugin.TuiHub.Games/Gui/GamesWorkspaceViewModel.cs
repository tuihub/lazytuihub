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
    private readonly LatestGameQuery libraryQuery = new();
    private readonly LatestGameQuery shelfQuery = new();
    private IReadOnlyList<GameShelfItem> all = [];
    private string scope = "All";
    private GameOrigin? source;
    private bool managingSources;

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
        Selection = new(games, CreateInspector, Shelf.Select);
        Sources = new(context, BrowseSource, ConnectAccount, ScanFolderAsync);
        content = Shelf;
    }

    public GamesNavigationViewModel Navigation { get; }
    public GamesShelfViewModel Shelf { get; }
    public GameSourcesViewModel Sources { get; }
    public GameSelectionViewModel Selection { get; }

    [ObservableProperty]
    private object content;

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
    public Task LoadAsync() => ExecuteTrackedAsync(RefreshDataAsync);

    private Task RefreshViewAsync(string? selectedGameId)
    {
        if (selectedGameId is not null)
            Selection.RevealAfterRefresh(selectedGameId);
        return LoadAsync();
    }

    private async Task RefreshDataAsync(CancellationToken token)
    {
        var snapshot = await libraryQuery.ReadAsync(
            Task.Run(
                () =>
                    new
                    {
                        Shelf = games.Shelf(),
                        Origins = games.CanViewSources ? games.Connections() : [],
                        Counts = games.CanViewSources
                            ? games.ConnectionCounts()
                            : new Dictionary<string, int>(StringComparer.Ordinal),
                    },
                token
            )
        );
        if (snapshot is null)
            return;

        all = snapshot.Shelf;
        if (source is { } active)
            source = snapshot.Origins.FirstOrDefault(origin => origin.Id.Equals(active.Id, StringComparison.Ordinal));
        Navigation.SetData(all, snapshot.Origins, snapshot.Counts, scope, source?.Id, managingSources);
        Sources.SetData(snapshot.Origins);

        if (managingSources && Selection.RevealId is null)
            return;
        if (await LoadShelfAsync(token))
            await Selection.RefreshAsync(all, token);
    }

    private async Task<bool> LoadShelfAsync(CancellationToken token)
    {
        var items = await shelfQuery.ReadAsync(
            source is { } origin ? Task.Run(() => games.Shelf(connection: origin.Id), token) : Task.FromResult(all)
        );
        if (items is null)
            return false;
        if (Selection.RevealId is { } reveal && (managingSources || !Shelf.Includes(items, scope, reveal)))
        {
            source = null;
            scope = "All";
            managingSources = false;
            Content = Shelf;
            Shelf.ClearSearchAndFilters();
            Navigation.Select(scope, null, false);
            items = all;
        }
        var heading = scope is "All" ? "All games" : scope;
        if (source is not null)
            heading = GameNames.OriginTitle(source);
        Shelf.SetData(items, all, heading, scope, Selection.Current?.Game.Entry.Id);
        return true;
    }

    private void Browse(GameNavigationItemViewModel item)
    {
        Selection.Close();
        source = item.Origin;
        scope = item.Scope;
        managingSources = false;
        Content = Shelf;
        Shelf.ClearSearchAndFilters();
        Navigation.Select(scope, source?.Id, false);
        _ = ExecuteTrackedAsync(LoadShelfAsync);
    }

    private void BrowseSource(GameOrigin origin) =>
        Browse(new(GameNames.OriginTitle(origin), origin.Label, "All", origin, 0));

    private void ShowSources()
    {
        Selection.Close();
        shelfQuery.Invalidate();
        managingSources = true;
        Content = Sources;
        Navigation.Select(scope, source?.Id, true);
    }

    private Task SelectAsync(string id) => ExecuteTrackedAsync(token => Selection.SelectAsync(id, token));

    private GameInspectorViewModel CreateInspector(GameDetails game) =>
        new(
            context,
            game,
            navigationService,
            () => OpenDrawer(new EditGameInfoDrawerViewModel(context, game)),
            () => IdentifyAsync(game),
            entry => OpenDrawer(new ReassignEntryDrawerViewModel(context, game, entry, all))
        );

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
