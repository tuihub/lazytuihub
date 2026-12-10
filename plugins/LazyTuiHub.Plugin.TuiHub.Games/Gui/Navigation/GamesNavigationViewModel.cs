using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Sdk.Avalonia;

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
    public ObservableCollection<GameNavigationItemViewModel> Library { get; } =
    [
        .. Scopes.Select(value =>
        {
            var label = value is "All" ? "All games" : value;
            return new GameNavigationItemViewModel(label, label, value, null, 0);
        }),
    ];
    public ObservableCollection<GameNavigationItemViewModel> Sources { get; } = [];

    [ObservableProperty]
    private GameNavigationItemViewModel? selectedItem;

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
            foreach (var item in Library)
                item.Count = GameOperations.FilterShelf(games, "", null, null, item.Scope).Count();
            CollectionSync.Reconcile(
                Sources,
                origins,
                item => item.Origin!.Id,
                origin => origin.Id,
                origin =>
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
                },
                (item, origin) =>
                {
                    var title = GameNames.OriginTitle(origin);
                    var tip = origin.Local ? origin.CurrentDevicePath ?? origin.Label : title;
                    item.Update(title, tip, origin, originCounts.GetValueOrDefault(origin.Id));
                },
                StringComparer.Ordinal
            );
            OnPropertyChanged(nameof(HasSources));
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
            if (managingSources)
                SelectedItem = null;
            else if (originId is null)
                SelectedItem = Library.FirstOrDefault(item => item.Scope.Equals(scope, StringComparison.Ordinal));
            else
                SelectedItem = Sources.FirstOrDefault(item =>
                    string.Equals(item.Origin?.Id, originId, StringComparison.Ordinal)
                );
            SourcesSelected = managingSources;
        }
        finally
        {
            suppressingSelection = false;
        }
    }

    partial void OnSelectedItemChanged(GameNavigationItemViewModel? value)
    {
        if (suppressingSelection || value is null)
            return;
        SourcesSelected = false;
        browse(value);
    }
}
