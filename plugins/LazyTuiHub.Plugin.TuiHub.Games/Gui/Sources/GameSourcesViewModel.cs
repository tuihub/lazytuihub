using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Humanizer;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GameSourcesViewModel : DesktopViewModel
{
    private readonly GamesWorkspaceContext context;
    private readonly Action<GameOrigin> browse;
    private readonly Action<GameAccountProvider> connect;
    private readonly Func<GameOrigin?, Task> scan;

    public GameSourcesViewModel(
        GamesWorkspaceContext context,
        Action<GameOrigin> browse,
        Action<GameAccountProvider> connect,
        Func<GameOrigin?, Task> scan
    )
        : base(context.RunOperation)
    {
        this.context = context;
        this.browse = browse;
        this.connect = connect;
        this.scan = scan;
    }

    public bool CanScan =>
        context.Operations.CanAdd
        && context.Operations.CanManageSources
        && context.Operations.InstallationScanners.Count > 0;

    [ObservableProperty]
    private IReadOnlyList<GameProviderGroupViewModel> platforms = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFolders))]
    private IReadOnlyList<GameSourceRowViewModel> folders = [];

    public bool HasFolders => Folders.Count > 0;

    internal void SetData(IReadOnlyList<GameOrigin> origins)
    {
        var games = context.Operations;
        Platforms = games
            .Platforms.Select(provider => provider.Id)
            .Concat(origins.Where(origin => !origin.Local).Select(origin => origin.Provider))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(id =>
            {
                var provider = games.Platforms.FirstOrDefault(item => item.Id.Equals(id, StringComparison.Ordinal));
                var rows = origins
                    .Where(origin => !origin.Local && origin.Provider.Equals(id, StringComparison.Ordinal))
                    .Select(Row)
                    .ToArray();
                var state = rows.Length == 0 ? "No accounts connected" : string.Empty;
                if (provider is null)
                    state = "Provider plugin unavailable. Saved collections remain available.";
                return new GameProviderGroupViewModel(
                    LibraryText.Name(id),
                    provider is not null && games.CanManageSources,
                    state,
                    rows,
                    new RelayCommand(() => connect(provider!), () => provider is not null && games.CanManageSources)
                );
            })
            .ToArray();
        Folders = origins.Where(origin => origin.Local).Select(Row).ToArray();
    }

    private GameSourceRowViewModel Row(GameOrigin origin)
    {
        var games = context.Operations;
        var canSync =
            games.CanManageSources
            && games.CanAdd
            && origin.Connected
            && (
                origin.Local
                    ? origin.CurrentDevicePath is { } path
                        && Directory.Exists(path)
                        && games.InstallationScanners.Any(scanner =>
                            scanner.Id.Equals(origin.Provider, StringComparison.Ordinal)
                        )
                    : games.Platforms.Any(provider => provider.Id.Equals(origin.Provider, StringComparison.Ordinal))
            );
        return new(
            origin,
            canSync,
            games.CanManageSources && origin.Connected,
            games.HasNews(origin),
            new AsyncRelayCommand(() => origin.Local ? RescanAsync(origin) : SyncAsync(origin), () => canSync),
            new RelayCommand(() => browse(origin)),
            new AsyncRelayCommand(() => DisconnectAsync(origin)),
            new AsyncRelayCommand(() => FollowAsync(origin))
        );
    }

    private Task RescanAsync(GameOrigin origin) => scan(origin);

    private Task SyncAsync(GameOrigin origin) =>
        ExecuteTrackedAsync(async token =>
        {
            var count = await context.Operations.Sync(origin.Id, token);
            await context.RefreshAsync(null);
            context.Toasts.Show("game".ToQuantity(count) + " synchronized.");
        });

    private Task DisconnectAsync(GameOrigin origin) =>
        ExecuteTrackedAsync(async token =>
        {
            if (
                !await context.Confirmations.ConfirmAsync(
                    "Disconnect " + origin.Label + "?",
                    "The last synchronized library snapshot is kept. You can reconnect this source later.",
                    "Disconnect",
                    destructive: true,
                    cancellationToken: token
                )
            )
                return;
            context.Operations.Disconnect(origin.Id);
            await context.RefreshAsync(null);
            context.Toasts.Show("Disconnected. The last library snapshot is still available.");
        });

    private Task FollowAsync(GameOrigin origin) =>
        ExecuteTrackedAsync(async token =>
        {
            int count;
            try
            {
                count = await context.Operations.FollowLibraryNews(origin.Id, token);
            }
            finally
            {
                await context.NotifyNewsChangedAsync();
            }
            context.Toasts.Show("Following news for " + "game".ToQuantity(count) + " in Reader.");
        });

    [RelayCommand]
    private Task ScanFolderAsync() => scan(null);
}
