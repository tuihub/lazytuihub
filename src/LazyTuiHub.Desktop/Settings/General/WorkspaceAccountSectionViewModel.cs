using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Desktop.Connection;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Desktop.Settings.General;

public sealed partial class WorkspaceAccountSectionViewModel : DesktopViewModel, IDisposable
{
    private readonly IDesktopPlatformService platform;
    private readonly IDesktopConfirmationService confirmation;
    private readonly IToastService toasts;

    public WorkspaceAccountSectionViewModel(
        WorkspaceConnectionManager connection,
        IDesktopPlatformService platform,
        IDesktopConfirmationService confirmation,
        IToastService toasts,
        RunDesktopOperation lifecycleRun
    )
        : base(lifecycleRun)
    {
        Connection = connection;
        this.platform = platform;
        this.confirmation = confirmation;
        this.toasts = toasts;
        RefreshPermissions();
        connection.PropertyChanged += ConnectionChanged;
    }

    public WorkspaceConnectionManager Connection { get; }
    public string ConnectionMode => Connection.IsRemote ? "Remote HTTPS Server" : "Local Workspace";
    public string CopyTargetLabel => Connection.IsRemote ? "Copy address" : "Copy path";
    public string PermissionSummary =>
        (Connection.RequiresAuthentication, Connection.Identity?.OwnsAccount == true) switch
        {
            (false, _) => "Single-account workspace · full access",
            (_, true) => "Personal account data: read and write. Additional resource grants are listed below.",
            _ => "Access to this account follows the resource grants below.",
        };

    [ObservableProperty]
    private IReadOnlyList<WorkspacePermissionItem> permissions = [];

    private void RefreshPermissions() =>
        Permissions = Connection
            .Identity?.Grants.Select(grant => new WorkspacePermissionItem(
                grant.Uri,
                (grant.CanRead, grant.CanWrite) switch
                {
                    (true, true) => "Read and write",
                    (true, false) => "Read",
                    (false, true) => "Write",
                    _ => "No access",
                }
            ))
            .ToArray()
            ?? [];

    private void ConnectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkspaceConnectionManager.Identity) or nameof(WorkspaceConnectionManager.Current))
        {
            RefreshPermissions();
            OnPropertyChanged(nameof(PermissionSummary));
            OnPropertyChanged(nameof(ConnectionMode));
            OnPropertyChanged(nameof(CopyTargetLabel));
        }
    }

    public void Dispose() => Connection.PropertyChanged -= ConnectionChanged;

    [RelayCommand]
    private Task CopyTargetAsync() =>
        ExecuteTrackedAsync(async _ =>
        {
            await platform.SetClipboardTextAsync(Connection.CurrentTarget);
            toasts.Show(Connection.IsRemote ? "Server address copied." : "Workspace path copied.");
        });

    [RelayCommand]
    private Task SwitchWorkspaceAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            if (
                await confirmation.ConfirmAsync(
                    "Switch workspace",
                    "Close this workspace and choose another local file or server?",
                    "Switch workspace",
                    cancellationToken: token
                )
            )
                await Connection.SwitchWorkspaceAsync(token);
        });

    [RelayCommand]
    private Task SignOutAsync() => ExecuteTrackedAsync(Connection.SignOutAsync);
}
