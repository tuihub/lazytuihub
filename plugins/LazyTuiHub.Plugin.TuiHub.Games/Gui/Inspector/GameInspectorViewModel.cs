using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GameInspectorViewModel : DesktopViewModel
{
    private const int DescriptionPreviewLength = 280;
    private readonly GamesWorkspaceContext context;
    private readonly IDesktopNavigationService navigation;

    public GameInspectorViewModel(
        GamesWorkspaceContext context,
        GameDetails game,
        IDesktopNavigationService navigation,
        Action edit,
        Func<Task> identify,
        Action<GameAvailability> reassign
    )
        : base(context.RunOperation)
    {
        this.context = context;
        this.navigation = navigation;
        Game = game;
        EditCommand = new RelayCommand(edit, () => CanEdit);
        IdentifyCommand = new AsyncRelayCommand(identify, () => CanEdit);
        var canReassign = CanEdit && context.Operations.CanManageSources;
        Installations = game
            .Availability.Where(entry => entry.Location is not null)
            .Select(entry => new GameObservationViewModel(entry, canReassign, new RelayCommand(() => reassign(entry))))
            .ToArray();
        Collections = game
            .Availability.Where(entry => entry.Location is null)
            .Select(entry => new GameObservationViewModel(entry, canReassign, new RelayCommand(() => reassign(entry))))
            .ToArray();
        Artwork = new(
            game.Entry.Title,
            Field(GameField.Cover),
            game.Availability.Select(entry => entry.Activity?.IconUrl).FirstOrDefault(url => url is not null),
            string.Empty
        );
        Provenance = new[] { new GameField("Library title", Title, "Personal library") }
            .Concat(Game.Fields.Select(item => item with { Source = GameNames.FormatSource(item.Source) }))
            .ToArray();
        Sessions = game
            .Sessions.Select(session => new GameSessionItem(
                session.Device,
                session.Start.ToLocalTime().ToString("g", System.Globalization.CultureInfo.CurrentCulture),
                GameNames.Duration(session.Duration)
            ))
            .ToArray();
    }

    public GameDetails Game { get; }
    public string Title => Game.Entry.Title;
    public string Alias =>
        string.Join(
            " · ",
            Game.Sources.Select(source => source.Title)
                .Prepend(Field(GameField.OtherTitle))
                .OfType<string>()
                .Where(name =>
                    !string.IsNullOrWhiteSpace(name) && !name.Equals(Title, StringComparison.OrdinalIgnoreCase)
                )
                .Distinct(StringComparer.OrdinalIgnoreCase)
        );
    public string Summary =>
        string.Join(
            " · ",
            new[] { Field(GameField.Released), Field(GameField.Developers), Field(GameField.Publishers) }.Where(value =>
                !string.IsNullOrWhiteSpace(value)
            )
        );
    public string Description =>
        LibraryText.Description(Game.Fields.FirstOrDefault(item => item.Name is GameField.Description));
    public bool HasAlias => !string.IsNullOrWhiteSpace(Alias);
    public bool HasSummary => !string.IsNullOrWhiteSpace(Summary);
    public bool HasCategories => Game.Entry.Categories.Length > 0;
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    public bool CanExpandDescription => Description.Length > DescriptionPreviewLength;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayedDescription), nameof(DescriptionToggleText))]
    private bool isDescriptionExpanded;

    public string DisplayedDescription =>
        IsDescriptionExpanded || !CanExpandDescription
            ? Description
            : Description[..DescriptionPreviewLength].TrimEnd() + "…";

    public string DescriptionToggleText => IsDescriptionExpanded ? "Show less" : "Show more";

    public GameCoverViewModel Artwork { get; }
    public IReadOnlyList<GameObservationViewModel> Installations { get; }
    public IReadOnlyList<GameObservationViewModel> Collections { get; }
    public IReadOnlyList<GameSessionItem> Sessions { get; }
    public bool HasInstallations => Installations.Count > 0;
    public bool HasCollections => Collections.Count > 0;
    public bool HasSessions => Sessions.Count > 0;
    public bool CanEdit => context.Operations.CanEdit(Game.Entry.Id);
    public bool CanFollow => context.Operations.HasNews(Game);
    public string Playtime
    {
        get
        {
            var minutes = Game.Availability.Select(entry => entry.Activity?.TotalMinutes).OfType<long>().ToArray();
            return minutes.Length > 0 ? GameNames.Duration(minutes.Sum()) : "No shared playtime";
        }
    }
    public string LastPlayed =>
        Game.Availability.Select(entry => entry.Activity?.LastPlayed).Max() is { } date
            ? "Last played " + date.ToLocalTime().ToString("g", System.Globalization.CultureInfo.CurrentCulture)
            : "Never played";
    public IRelayCommand EditCommand { get; }
    public IAsyncRelayCommand IdentifyCommand { get; }
    public IReadOnlyList<GameField> Provenance { get; }

    private string? Field(string name) =>
        Game.Fields.FirstOrDefault(item => item.Name.Equals(name, StringComparison.Ordinal))?.Value;

    [RelayCommand]
    private void ToggleDescription() => IsDescriptionExpanded = !IsDescriptionExpanded;

    [RelayCommand]
    private Task AutoFillAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            var count = await context.Operations.Fill(Game.Entry.Id, token);
            await context.RefreshAsync(Game.Entry.Id);
            context.Toasts.Show(
                count == 0
                    ? "No new matches. Use Identify to search the catalogs."
                    : $"Linked {count} metadata sources."
            );
        });

    [RelayCommand]
    private Task FollowNewsAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            try
            {
                await context.Operations.FollowNews(Game.Entry.Id, token);
            }
            finally
            {
                await context.NotifyNewsChangedAsync();
            }
            context.Toasts.Show(
                "Game news is available in Reader.",
                actionText: "Open Reader",
                actionCommand: OpenReaderCommand
            );
        });

    [RelayCommand]
    private async Task OpenReaderAsync() => await navigation.NavigateAsync("lazytuihub.plugin.tuihub.articles/reader");

    internal sealed record GameSessionItem(string Device, string Started, string Duration);
}
