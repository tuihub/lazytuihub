using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Desktop.Connection;

public sealed partial class ConnectionViewModel : ObservableObject, IAsyncDisposable
{
    private const string LocalMode = "Local Workspace";
    private const string RemoteMode = "Remote Server";
    private readonly WorkspaceConnectionManager connection;
    private readonly Action? toggleColor;
    private readonly DesktopSession operations = new();
    public IReadOnlyList<string> Modes { get; } = [LocalMode, RemoteMode];
    public LocalConnectionViewModel Local { get; }
    public SignInViewModel SignIn { get; }
    public RecentConnectionsViewModel Recent { get; }
    public bool IsInputEnabled => !IsBusy && connection.State != WorkspaceConnectionState.Opening;
    public bool IsWorking => !IsInputEnabled;

    [ObservableProperty]
    private string mode = LocalMode;

    [ObservableProperty]
    private object? activeForm;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private bool isLocked;

    [ObservableProperty]
    private bool sessionExpired;

    [ObservableProperty]
    private string targetSummary = string.Empty;

    [ObservableProperty]
    private string? errorMessage;

    public ConnectionViewModel(
        WorkspaceConnectionManager connection,
        IDesktopPlatformService platform,
        Action? toggleColor = null
    )
    {
        this.connection = connection;
        this.toggleColor = toggleColor;
        Local = new(connection, platform, RunAsync);
        SignIn = new(connection, RunAsync);
        Recent = new(connection.Recent, UseRecent);
        connection.PropertyChanged += ConnectionChanged;
        RestoreTarget();
        Update();
    }

    partial void OnModeChanged(string value)
    {
        SignIn.Password = string.Empty;
        UpdateForm();
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsInputEnabled));
        OnPropertyChanged(nameof(IsWorking));
    }

    private async Task RunAsync(Func<CancellationToken, Task> operation)
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            await operations.RunAsync(operation);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ConnectionChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (
            string.Equals(
                args.PropertyName,
                nameof(WorkspaceConnectionManager.RequestedTarget),
                StringComparison.Ordinal
            )
        )
            RestoreTarget();
        Update();
    }

    private void RestoreTarget()
    {
        if (connection.RequestedTarget is not { } target)
            return;
        SignIn.Password = string.Empty;
        Mode = connection.RequestedIsRemote ? RemoteMode : LocalMode;
        if (connection.RequestedIsRemote)
            SignIn.Endpoint = target;
        else
            Local.LocalPath = target;
    }

    private void Update()
    {
        OnPropertyChanged(nameof(IsInputEnabled));
        OnPropertyChanged(nameof(IsWorking));
        IsLocked =
            connection.State is WorkspaceConnectionState.AuthenticationRequired or WorkspaceConnectionState.Connected;
        SessionExpired = connection.SessionExpired;
        TargetSummary = connection.Current?.Summary ?? string.Empty;
        ErrorMessage = connection.ErrorMessage;
        SignIn.CanEditEndpoint = !IsLocked;
        if (connection.Identity is { } identity)
            SignIn.Username = identity.Username;
        if (connection.State == WorkspaceConnectionState.Connected)
            SignIn.Password = string.Empty;
        UpdateForm();
    }

    private void UpdateForm() =>
        ActiveForm = IsLocked || string.Equals(Mode, RemoteMode, StringComparison.Ordinal) ? SignIn : Local;

    [RelayCommand]
    private async Task SwitchWorkspaceAsync()
    {
        await RunAsync(async token =>
        {
            try
            {
                await connection.SwitchWorkspaceAsync(token);
                SignIn.Password = string.Empty;
            }
            catch (Exception error)
            {
                ErrorMessage = error.GetBaseException().Message;
            }
        });
    }

    private void UseRecent(RecentConnection recent)
    {
        SignIn.Password = string.Empty;
        Mode = recent.IsRemote ? RemoteMode : LocalMode;
        if (recent.IsRemote)
        {
            SignIn.Endpoint = recent.Target;
            SignIn.Username = recent.Username;
        }
        else
            Local.LocalPath = recent.Target;
    }

    [RelayCommand]
    private void ToggleColor()
    {
        try
        {
            toggleColor?.Invoke();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = $"Could not save appearance settings: {error.Message}";
        }
    }

    public async ValueTask DisposeAsync()
    {
        connection.PropertyChanged -= ConnectionChanged;
        await operations.StopAsync();
        operations.Dispose();
    }
}
