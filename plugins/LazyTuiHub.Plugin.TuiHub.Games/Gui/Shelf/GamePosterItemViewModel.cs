using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GamePosterItemViewModel : ObservableObject
{
    public GamePosterItemViewModel(GameShelfItem game, bool selected, Func<string, Task> select)
    {
        Game = game;
        isSelected = selected;
        SelectCommand = new AsyncRelayCommand(() => select(Game.Id));
        Artwork = new(
            game.Title,
            game.Cover,
            game.IconUrl,
            game.Providers.Length > 0 ? string.Join(" · ", game.Providers.Select(LibraryText.Name)) : game.Summary
        );
    }

    public GameShelfItem Game { get; }
    public GameCoverViewModel Artwork { get; }
    public IAsyncRelayCommand SelectCommand { get; }
    public string Title => Game.Title;
    public string Subtitle =>
        string.Join(
            " · ",
            Game.Aliases.Where(alias => !alias.Equals(Game.Title, StringComparison.OrdinalIgnoreCase))
                .Take(1)
                .Concat(Game.Categories)
                .DefaultIfEmpty(Game.Summary)
        );
    public string Caption => Game.TotalMinutes is { } minutes ? GameNames.Duration(minutes) : Game.Summary;
    public string LastPlayed =>
        Game.LastPlayed?.ToLocalTime().ToString("d", System.Globalization.CultureInfo.CurrentCulture) ?? "Never played";
    public string BadgeText =>
        (Game.Installations > 0, Game.NeedsMatch) switch
        {
            (true, _) => "Installed",
            (_, true) => "Needs match",
            _ => string.Empty,
        };
    public bool HasBadge => BadgeText.Length > 0;

    [ObservableProperty]
    private bool isSelected;
}
