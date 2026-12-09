using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class IdentifyGameDrawerViewModel : GameDrawerViewModel
{
    private readonly string gameId;

    public IdentifyGameDrawerViewModel(GamesWorkspaceContext context, GameDetails game)
        : base(context)
    {
        gameId = game.Entry.Id;
        query = game.Entry.Title;
        Catalogs = context.Operations.Platforms.Select(provider => new GameCatalogOption(provider.Id)).ToArray();
        selectedCatalog = Catalogs.Count > 0 ? Catalogs[0] : null;
        UpdateSources(game);
    }

    public IReadOnlyList<GameCatalogOption> Catalogs { get; }
    public bool HasCatalogs => Catalogs.Count > 0;
    public bool HasSuggestions => Suggestions.Count > 0;
    public bool HasLinkedSources => LinkedSources.Count > 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    private string query;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    private GameCatalogOption? selectedCatalog;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLinkedSources))]
    private IReadOnlyList<GameCatalogItemViewModel> linkedSources = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuggestions))]
    private IReadOnlyList<GameCatalogItemViewModel> suggestions = [];

    [ObservableProperty]
    private IReadOnlyList<GameCatalogItemViewModel> results = [];

    [ObservableProperty]
    private string? searchNotice;

    private bool CanSearch() => SelectedCatalog is not null && !string.IsNullOrWhiteSpace(Query);

    [RelayCommand]
    private Task LoadAsync(CancellationToken token) => ExecuteTrackedAsync(RefreshSuggestionsAsync, token);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private Task SearchAsync(CancellationToken token) =>
        ExecuteTrackedAsync(
            async ct =>
            {
                var matches = await Context.Operations.Search(SelectedCatalog!.Id, Query.Trim(), ct);
                Results = matches
                    .Select(source => GameCatalogItemViewModel.FromMetadata(source, LinkCommand, UnlinkCommand))
                    .ToArray();
                SearchNotice = Results.Count == 0 ? "No catalog matches. Try another title or catalog." : null;
            },
            token
        );

    [RelayCommand]
    private Task LinkAsync(CatalogKey key, CancellationToken token) =>
        ExecuteTrackedAsync(
            async ct =>
            {
                await Context.Operations.Link(gameId, key.Provider, key.Id, ct);
                await RefreshAfterChangeAsync(ct);
                Context.Toasts.Show("Catalog source linked or refreshed.");
            },
            token
        );

    [RelayCommand]
    private Task UnlinkAsync(CatalogKey key, CancellationToken token) =>
        ExecuteTrackedAsync(
            async ct =>
            {
                Context.Operations.Unlink(gameId, key.Provider, key.Id);
                await RefreshAfterChangeAsync(ct);
                Context.Toasts.Show("Catalog source unlinked.");
            },
            token
        );

    private async Task RefreshAfterChangeAsync(CancellationToken token)
    {
        UpdateSources(Context.Operations.Show(gameId));
        await Context.RefreshAsync(gameId);
        await RefreshSuggestionsAsync(token);
    }

    private void UpdateSources(GameDetails game) =>
        LinkedSources = game
            .Sources.Select(source => GameCatalogItemViewModel.FromMetadata(source, LinkCommand, UnlinkCommand, true))
            .ToArray();

    private async Task RefreshSuggestionsAsync(CancellationToken token)
    {
        var keys = await Context.Operations.Candidates(gameId, token);
        Suggestions = keys.Where(key =>
                Catalogs.Any(catalog => catalog.Id.Equals(key.Provider, StringComparison.Ordinal))
                && !LinkedSources.Any(source => source.Key == key)
            )
            .Select(key => GameCatalogItemViewModel.FromKey(key, LinkCommand, UnlinkCommand))
            .ToArray();
    }
}
