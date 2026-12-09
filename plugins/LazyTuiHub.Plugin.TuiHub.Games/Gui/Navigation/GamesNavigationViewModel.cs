using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GamesNavigationViewModel(
    bool canViewSources,
    Action<GameNavigationItemViewModel> browse,
    Action showSources
) : ObservableObject
{
    private static readonly string[] Scopes = ["All", "Installed", "Online", "Needs match"];

    public bool CanViewSources { get; } = canViewSources;
    public IRelayCommand ShowSourcesCommand { get; } = new RelayCommand(showSources);

    [ObservableProperty]
    private IReadOnlyList<GameNavigationItemViewModel> library = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSources))]
    private IReadOnlyList<GameNavigationItemViewModel> sources = [];

    [ObservableProperty]
    private bool sourcesSelected;

    public bool HasSources => Sources.Count > 0;

    internal void SetData(
        IReadOnlyList<GameShelfItem> games,
        IReadOnlyList<GameOrigin> origins,
        IReadOnlyDictionary<string, IReadOnlyList<GameShelfItem>> sourceGames,
        string scope,
        string? originId,
        bool managingSources
    )
    {
        Library = Scopes
            .Select(value => new GameNavigationItemViewModel(
                value is "All" ? "All games" : value,
                value,
                null,
                GameOperations.FilterShelf(games, "", null, null, value).Count(),
                browse
            ))
            .ToArray();
        Sources = origins
            .Select(origin => new GameNavigationItemViewModel(
                (origin.Local ? "Local" : LibraryText.Name(origin.Provider)) + " · " + origin.Label,
                "All",
                origin,
                sourceGames[origin.Id].Count,
                browse
            ))
            .ToArray();
        Select(scope, originId, managingSources);
    }

    internal void Select(string scope, string? originId, bool managingSources)
    {
        foreach (var item in Library)
            item.IsSelected =
                !managingSources && originId is null && item.Scope.Equals(scope, StringComparison.Ordinal);
        foreach (var item in Sources)
            item.IsSelected = !managingSources && string.Equals(item.Origin?.Id, originId, StringComparison.Ordinal);
        SourcesSelected = managingSources;
    }
}
