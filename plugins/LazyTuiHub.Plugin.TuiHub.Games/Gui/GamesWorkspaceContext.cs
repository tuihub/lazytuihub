using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed record GamesWorkspaceContext(
    GameOperations Operations,
    IToastService Toasts,
    IDesktopPlatformService Platform,
    IDesktopConfirmationService Confirmations,
    IDesktopWorkspaceNotifications Notifications,
    RunDesktopOperation RunOperation,
    Func<string?, Task> RefreshAsync,
    Action CloseDrawer
)
{
    private static readonly HashSet<string> NewsGroups = new(StringComparer.Ordinal) { "articles", "rss" };

    public Task NotifyNewsChangedAsync() => Notifications.NotifyChangedAsync(NewsGroups);

    public IReadOnlyList<GameOrigin> Origins => Operations.CanViewSources ? Operations.Connections() : [];
}
