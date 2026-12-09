using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed partial class GameCatalogSettingsViewModel(
    IEnumerable<SqliteGameProvider> catalogs,
    GameOperations games,
    RunDesktopOperation run
) : DesktopViewModel(run), IWorkspaceViewModel
{
    private static readonly string[] CatalogProviders = ["bangumi", "vndb"];

    [ObservableProperty]
    private IReadOnlyList<GameCatalogStatus> offlineCatalogs = [];

    [ObservableProperty]
    private string steamState = string.Empty;

    public Task InitializeAsync() => RefreshStatusAsync();

    public Task RefreshAsync(IReadOnlySet<string> changedGroups) => RefreshStatusAsync();

    [RelayCommand]
    private Task RefreshStatusAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            var rows = new List<GameCatalogStatus>();
            foreach (var id in CatalogProviders)
            {
                var catalog = catalogs.FirstOrDefault(item => item.ProviderId.Equals(id, StringComparison.Ordinal));
                var status = "Provider plugin is not enabled.";
                if (catalog is not null)
                {
                    try
                    {
                        await catalog.CheckAvailabilityAsync(token);
                        status = "Ready — catalog opened and provider query checked.";
                    }
                    catch (Exception error) when (error is not OperationCanceledException)
                    {
                        status = error.GetBaseException().Message;
                    }
                }
                rows.Add(
                    new(
                        LibraryText.Name(id),
                        catalog?.DatabasePath ?? "Enable the provider plugin to inspect its configured catalog path.",
                        status,
                        "Configure Games:"
                            + id
                            + ":Database, or place "
                            + id
                            + ".sqlite in the workspace catalogs folder. Restart after changing configuration."
                    )
                );
            }
            OfflineCatalogs = rows;
            var steam = games.Platforms.FirstOrDefault(provider => provider.Id is "steam");
            SteamState = steam switch
            {
                null => "Steam provider plugin is not enabled.",
                { UsesToken: true } => "No shared Steam Web API key. Connect each account with a personal key.",
                _ => "Shared Steam Web API key is configured. Its value is kept private.",
            };
        });
}
