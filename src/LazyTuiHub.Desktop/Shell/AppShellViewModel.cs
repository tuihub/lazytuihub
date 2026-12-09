using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Desktop.Connection;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Desktop;

public sealed partial class AppShellViewModel : ObservableObject, IAsyncDisposable
{
    private readonly WorkspaceConnectionManager connections;
    private readonly DesktopHostServices services;
    private readonly DesktopAppearance appearance;
    private readonly string? initialDatabase;
    private readonly DesktopSession lifecycle = new();
    private ConnectedWorkspace? activeWorkspace;
    private Task? initialization;

    [ObservableProperty]
    private object? currentContent;

    [ObservableProperty]
    private bool isStopping;

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private string? appearanceError;
    public ConnectionViewModel Connection { get; }
    public ShellWorkspaceViewModel? Workspace { get; private set; }
    public bool HasWorkspace => !IsStopping && Workspace is not null;
    public bool CanOpenOperations => !IsStopping && Workspace?.CanRunOperations == true;
    public bool CanToggleSidebar => HasWorkspace && Workspace?.CanTogglePane == true;
    public ToastService Toasts => services.Toasts;
    public event EventHandler? WorkspaceChanged;

    public AppShellViewModel(
        WorkspaceConnectionManager connections,
        DesktopHostServices services,
        DesktopAppearance appearance,
        string? initialDatabase = null
    )
    {
        this.connections = connections;
        this.services = services;
        this.appearance = appearance;
        AppearanceError = appearance.LoadError;
        this.initialDatabase = initialDatabase;
        Connection = new(connections, services.Platform, ToggleColor);
        CurrentContent = Connection;
        connections.PropertyChanged += ConnectionChanged;
        appearance.LoadErrorChanged += AppearanceLoadErrorChanged;
    }

    public Task InitializeAsync() => initialization ??= lifecycle.RunAsync(token => connections.InitializeAsync(token));

    partial void OnIsStoppingChanged(bool value) => UpdateCommandAvailability();

    private void ConnectionChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (
            args.PropertyName
            is not (nameof(WorkspaceConnectionManager.State) or nameof(WorkspaceConnectionManager.Current))
        )
            return;
        try
        {
            ErrorMessage = null;
            if (connections.Current is { } current)
                appearance.AttachWorkspace(current.IsRemote ? initialDatabase : current.Target);
            AppearanceError = appearance.LoadError;
            if (connections.State != WorkspaceConnectionState.Connected)
            {
                if (Workspace is not null)
                    Workspace.PropertyChanged -= WorkspacePropertyChanged;
                services.CloseOperations();
                services.Toasts.Clear();
                Workspace = null;
                services.Navigate = null;
                services.Refresh = null;
                CurrentContent = Connection;
                activeWorkspace = null;
            }
            else if (activeWorkspace != connections.Current)
            {
                activeWorkspace = connections.Current;
                Workspace = new(connections, services, appearance, lifecycle.RunAsync);
                Workspace.PropertyChanged += WorkspacePropertyChanged;
                services.Navigate = Workspace.NavigateToAsync;
                services.Refresh = Workspace.RefreshAsync;
                CurrentContent = Workspace;
                Workspace.Initialize();
            }
        }
        catch (Exception error)
        {
            ErrorMessage = "Could not open workspace UI: " + error.GetBaseException().Message;
            Workspace = null;
            CurrentContent = Connection;
            services.Navigate = null;
            services.Refresh = null;
        }
        OnPropertyChanged(nameof(Workspace));
        UpdateCommandAvailability();
        WorkspaceChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateCommandAvailability()
    {
        OnPropertyChanged(nameof(HasWorkspace));
        OnPropertyChanged(nameof(CanOpenOperations));
        OnPropertyChanged(nameof(CanToggleSidebar));
        OpenSettingsCommand.NotifyCanExecuteChanged();
        OpenOperationsCommand.NotifyCanExecuteChanged();
        ToggleSidebarCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(HasWorkspace))]
    private void OpenSettings()
    {
        Workspace?.ShowSettings();
    }

    [RelayCommand(CanExecute = nameof(CanToggleSidebar))]
    private void ToggleSidebar() => Workspace?.TogglePane();

    [RelayCommand(CanExecute = nameof(CanOpenOperations))]
    private Task OpenOperationsAsync() =>
        Workspace is { CanRunOperations: true } workspace
            ? services.ShowOperationsAsync(workspace.Operations)
            : Task.CompletedTask;

    private void ToggleColor()
    {
        try
        {
            appearance.Change(
                appearance.Preferences with
                {
                    Color = appearance.Preferences.Color == ColorMode.Dark ? ColorMode.Light : ColorMode.Dark,
                }
            );
            AppearanceError = appearance.LoadError;
        }
        catch (Exception error)
        {
            AppearanceError = "Could not save appearance settings: " + error.GetBaseException().Message;
        }
    }

    public async ValueTask DisposeAsync()
    {
        IsStopping = true;
        services.CloseOperations();
        services.Navigate = null;
        services.Refresh = null;
        connections.PropertyChanged -= ConnectionChanged;
        appearance.LoadErrorChanged -= AppearanceLoadErrorChanged;
        if (Workspace is not null)
            Workspace.PropertyChanged -= WorkspacePropertyChanged;
        await lifecycle.StopAsync();
        await Connection.DisposeAsync();
        await connections.DisposeAsync();
        services.Toasts.Dispose();
        lifecycle.Dispose();
    }

    private void WorkspacePropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (string.Equals(args.PropertyName, nameof(ShellWorkspaceViewModel.CanTogglePane), StringComparison.Ordinal))
            UpdateCommandAvailability();
    }

    private void AppearanceLoadErrorChanged(object? sender, EventArgs args) => AppearanceError = appearance.LoadError;
}
