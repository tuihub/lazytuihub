using CommunityToolkit.Mvvm.ComponentModel;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GameSelectionViewModel(
    GameOperations games,
    Func<GameDetails, GameInspectorViewModel> createInspector,
    Action<string?> selectOnShelf
) : ObservableObject
{
    private readonly LatestGameQuery query = new();
    private (string Id, bool Reveal)? pending;
    private bool isOpen;

    [ObservableProperty]
    private GameInspectorViewModel? current;

    public bool IsOpen
    {
        get => isOpen;
        set
        {
            if (!value)
            {
                query.Invalidate();
                pending = null;
            }
            SetProperty(ref isOpen, value);
        }
    }

    internal string? RevealId => pending is { Reveal: true } selection ? selection.Id : null;

    internal void Close() => IsOpen = false;

    internal void RevealAfterRefresh(string id)
    {
        query.Invalidate();
        pending = (id, true);
    }

    internal Task SelectAsync(string id, CancellationToken token)
    {
        pending = (id, false);
        return LoadAsync(id, token);
    }

    internal Task RefreshAsync(IReadOnlyList<GameShelfItem> library, CancellationToken token)
    {
        var id = pending?.Id ?? Current?.Game.Entry.Id;
        if (id is null)
            return Task.CompletedTask;
        if (library.Any(game => game.Id.Equals(id, StringComparison.Ordinal)))
            return IsOpen || pending is not null ? LoadAsync(id, token) : Task.CompletedTask;
        Close();
        Current = null;
        selectOnShelf(null);
        return Task.CompletedTask;
    }

    private async Task LoadAsync(string id, CancellationToken token)
    {
        var detail = await query.ReadAsync(Task.Run(() => games.Show(id), token));
        if (detail is null)
            return;
        pending = null;
        Current = createInspector(detail);
        selectOnShelf(id);
        IsOpen = true;
    }
}
