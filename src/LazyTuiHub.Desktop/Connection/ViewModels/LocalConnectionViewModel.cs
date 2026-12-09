using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Desktop.Connection;

public sealed partial class LocalConnectionViewModel(
    WorkspaceConnectionManager connection,
    IDesktopPlatformService platform,
    RunDesktopOperation run
) : DesktopViewModel(run)
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenCommand))]
    private string localPath = string.Empty;

    private bool CanOpen() => !string.IsNullOrWhiteSpace(LocalPath);

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private Task OpenAsync() => ExecuteTrackedAsync(token => connection.OpenLocalAsync(LocalPath.Trim(), token));

    [RelayCommand]
    private Task BrowseAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            var path = await platform.PickFileAsync("Open workspace database", ["db", "sqlite", "sqlite3"], token);
            if (path is not null)
                LocalPath = path;
        });

    [RelayCommand]
    private Task NewAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            var path = await platform.SaveFileAsync("Create workspace database", "workspace.db", ["db"], token);
            if (path is not null)
                LocalPath = path;
        });
}
