using System.Windows.Input;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Plugin.TuiHub.Games.Desktop;

internal sealed record GameSourceRowViewModel(
    GameOrigin Origin,
    bool CanSync,
    bool CanDisconnect,
    bool CanFollow,
    ICommand SyncCommand,
    ICommand BrowseCommand,
    ICommand DisconnectCommand,
    ICommand FollowCommand
)
{
    public bool IsLocal => Origin.Local;
    public string Title => Origin.Local ? Origin.CurrentDevicePath ?? Origin.Label : Origin.Label;
    public string State => Origin.Connected ? "Connected" : "Disconnected";
    public BadgeTone StateTone => Origin.Connected ? BadgeTone.Success : BadgeTone.Neutral;
    public string Description
    {
        get
        {
            if (!Origin.Local)
                return Origin.ExternalId + " · " + Origin.Description;
            var reachable = Origin.CurrentDevicePath is { } path && Directory.Exists(path);
            return LibraryText.Name(Origin.Provider)
                + " · "
                + (reachable ? "Folder available" : "Folder unavailable on this device");
        }
    }
    public string SyncText => Origin.Local ? "Rescan" : "Sync";
}
