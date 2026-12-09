using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Humanizer;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GamesShelfViewModel : ObservableObject
{
    private const string TitleSort = "Title";
    private readonly Func<string, Task> select;
    private IReadOnlyList<GameShelfItem> all = [];
    private string scope = "All";
    private string? selectedId;
    private bool suppressingFilters;
    private static readonly GameFilterOption AllCategories = new(null, "All categories");
    private static readonly GameFilterOption AllProviders = new(null, "All providers");

    public GamesShelfViewModel(bool canAdd, bool canViewSources, Func<string, Task> select, Action add, Action sources)
    {
        CanAdd = canAdd;
        CanViewSources = canViewSources;
        this.select = select;
        AddCommand = new RelayCommand(add, () => CanAdd);
        ShowSourcesCommand = new RelayCommand(sources, () => CanViewSources);
        ClearSearchAndFiltersCommand = new RelayCommand(ClearSearchAndFilters);
    }

    public bool CanAdd { get; }
    public bool CanViewSources { get; }
    public IRelayCommand AddCommand { get; }
    public IRelayCommand ShowSourcesCommand { get; }
    public IRelayCommand ClearSearchAndFiltersCommand { get; }
    public static IReadOnlyList<string> SortOptions { get; } = [TitleSort, "Recently played", "Most played"];

    [ObservableProperty]
    private bool isSearchTarget = true;

    [ObservableProperty]
    private string title = "All games";

    [ObservableProperty]
    private string search = string.Empty;

    [ObservableProperty]
    private string sort = TitleSort;

    [ObservableProperty]
    private GameFilterOption? category = AllCategories;

    [ObservableProperty]
    private GameFilterOption? provider = AllProviders;

    [ObservableProperty]
    private IReadOnlyList<GameFilterOption> categories = [AllCategories];

    [ObservableProperty]
    private IReadOnlyList<GameFilterOption> providers = [AllProviders];

    [ObservableProperty]
    private bool libraryEmpty;

    [ObservableProperty]
    private string subtitle = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPosters))]
    [NotifyPropertyChangedFor(nameof(ShowRows))]
    [NotifyPropertyChangedFor(nameof(ViewAction))]
    [NotifyPropertyChangedFor(nameof(ViewIcon))]
    private bool isList;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    [NotifyPropertyChangedFor(nameof(ShowPosters))]
    [NotifyPropertyChangedFor(nameof(ShowRows))]
    private IReadOnlyList<GamePosterItemViewModel> items = [];

    public bool IsEmpty => Items.Count == 0;
    public bool ShowPosters => !IsList && !IsEmpty;
    public bool ShowRows => IsList && !IsEmpty;
    public UniversalSymbol ViewIcon => IsList ? UniversalSymbol.GridView : UniversalSymbol.ListView;
    public string ViewAction => IsList ? "Poster grid" : "List view";
    public bool HasExtraFilters => Category?.Value is not null || Provider?.Value is not null;
    public ActionEmphasis FilterEmphasis => HasExtraFilters ? ActionEmphasis.Prominent : ActionEmphasis.Quiet;

    partial void OnSearchChanged(string value)
    {
        if (!suppressingFilters)
            ApplyFilters();
    }

    partial void OnSortChanged(string value)
    {
        if (!suppressingFilters)
            ApplyFilters();
    }

    partial void OnCategoryChanged(GameFilterOption? value)
    {
        if (!suppressingFilters)
            ApplyFilters();
    }

    partial void OnProviderChanged(GameFilterOption? value)
    {
        if (!suppressingFilters)
            ApplyFilters();
    }

    internal void SetData(
        IReadOnlyList<GameShelfItem> games,
        IReadOnlyList<GameShelfItem> library,
        string heading,
        string selectedScope,
        string? id
    )
    {
        suppressingFilters = true;
        try
        {
            all = games;
            scope = selectedScope;
            selectedId = id;
            Title = heading;
            LibraryEmpty = library.Count == 0;
            Categories = GameFilterOption.From(library.SelectMany(game => game.Categories), AllCategories);
            Providers = GameFilterOption.From(
                library.SelectMany(game => game.Providers),
                AllProviders,
                LibraryText.Name
            );
            Category = Categories.FirstOrDefault(value =>
                string.Equals(value.Value, Category?.Value, StringComparison.Ordinal)
            ) ?? AllCategories;
            Provider = Providers.FirstOrDefault(value =>
                string.Equals(value.Value, Provider?.Value, StringComparison.Ordinal)
            ) ?? AllProviders;
        }
        finally
        {
            suppressingFilters = false;
        }
        ApplyFilters();
    }

    internal void Select(string? id)
    {
        selectedId = id;
        foreach (var item in Items)
            item.IsSelected = string.Equals(item.Game.Id, id, StringComparison.Ordinal);
    }

    internal bool Includes(IReadOnlyList<GameShelfItem> games, string selectedScope, string id) =>
        GameOperations
            .FilterShelf(games, Search, Category?.Value, Provider?.Value, selectedScope)
            .Any(game => game.Id.Equals(id, StringComparison.Ordinal));

    private void ApplyFilters()
    {
        Items = GameOperations
            .FilterShelf(all, Search, Category?.Value, Provider?.Value, scope, Sort)
            .Select(game => new GamePosterItemViewModel(
                game,
                string.Equals(game.Id, selectedId, StringComparison.Ordinal),
                select
            ))
            .ToArray();
        var total = GameOperations.FilterShelf(all, "", null, null, scope).Count();
        Subtitle = Items.Count == total ? "game".ToQuantity(total) : $"{Items.Count} of {"game".ToQuantity(total)}";
        OnPropertyChanged(nameof(HasExtraFilters));
        OnPropertyChanged(nameof(FilterEmphasis));
    }

    [RelayCommand]
    private void ToggleView() => IsList = !IsList;

    [RelayCommand]
    private void ResetFilters()
    {
        suppressingFilters = true;
        try
        {
            Category = AllCategories;
            Provider = AllProviders;
            Sort = TitleSort;
        }
        finally
        {
            suppressingFilters = false;
        }
        ApplyFilters();
    }

    internal void ClearSearchAndFilters()
    {
        suppressingFilters = true;
        try
        {
            Search = string.Empty;
            Category = AllCategories;
            Provider = AllProviders;
            Sort = TitleSort;
        }
        finally
        {
            suppressingFilters = false;
        }
        ApplyFilters();
    }
}
