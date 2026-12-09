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
    private bool suppressingSelection;

    public bool CanViewSources { get; } = canViewSources;
    public IRelayCommand ShowSourcesCommand { get; } = new RelayCommand(showSources);

    [ObservableProperty]
    private IReadOnlyList<GameNavigationItemViewModel> library = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSources))]
    private IReadOnlyList<GameNavigationItemViewModel> sources = [];

    [ObservableProperty]
    private GameNavigationItemViewModel? selectedLibraryItem;

    [ObservableProperty]
    private GameNavigationItemViewModel? selectedSourceItem;

    [ObservableProperty]
    private bool sourcesSelected;

    public bool HasSources => Sources.Count > 0;

    internal void SetData(
        IReadOnlyList<GameShelfItem> games,
        IReadOnlyList<GameOrigin> origins,
        IReadOnlyDictionary<string, int> originCounts,
        string scope,
        string? originId,
        bool managingSources
    )
    {
        suppressingSelection = true;
        try
        {
            Library = Scopes
                .Select(value =>
                {
                    var label = value is "All" ? "All games" : value;
                    return new GameNavigationItemViewModel(
                        label,
                        label,
                        value,
                        null,
                        GameOperations.FilterShelf(games, "", null, null, value).Count()
                    );
                })
                .ToArray();
            Sources = origins
                .Select(origin =>
                {
                    var title = GameNames.OriginTitle(origin);
                    var tip = origin.Local ? origin.CurrentDevicePath ?? origin.Label : title;
                    return new GameNavigationItemViewModel(
                        title,
                        tip,
                        "All",
                        origin,
                        originCounts.GetValueOrDefault(origin.Id)
                    );
                })
                .ToArray();
            Select(scope, originId, managingSources);
        }
        finally
        {
            suppressingSelection = false;
        }
    }

    internal void Select(string scope, string? originId, bool managingSources)
    {
        suppressingSelection = true;
        try
        {
            SelectedLibraryItem =
                !managingSources && originId is null
                    ? Library.FirstOrDefault(item => item.Scope.Equals(scope, StringComparison.Ordinal))
                    : null;
            SelectedSourceItem =
                !managingSources && originId is not null
                    ? Sources.FirstOrDefault(item => string.Equals(item.Origin?.Id, originId, StringComparison.Ordinal))
                    : null;
            SourcesSelected = managingSources;
        }
        finally
        {
            suppressingSelection = false;
        }
    }

    partial void OnSelectedLibraryItemChanged(GameNavigationItemViewModel? value)
    {
        if (suppressingSelection || value is null)
            return;
        SelectedSourceItem = null;
        SourcesSelected = false;
        browse(value);
    }

    partial void OnSelectedSourceItemChanged(GameNavigationItemViewModel? value)
    {
        if (suppressingSelection || value is null)
            return;
        SelectedLibraryItem = null;
        SourcesSelected = false;
        browse(value);
    }
}
