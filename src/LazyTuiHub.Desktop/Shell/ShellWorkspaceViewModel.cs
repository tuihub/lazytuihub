using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Desktop.Connection;
using LazyTuiHub.Desktop.Settings;
using LazyTuiHub.Desktop.Settings.Developer;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Desktop;

public sealed partial class ShellWorkspaceViewModel : DesktopViewModel
{
    private readonly ConnectedWorkspace workspace;
    private readonly DesktopWorkspaceViews views;
    private readonly DesktopHostServices hostServices;
    private readonly DesktopAppearance appearance;
    private readonly RunDesktopOperation run;
    private readonly RunDesktopOperation lifecycleRun;

    [ObservableProperty]
    private ShellDestination? selectedDestination;

    [ObservableProperty]
    private Control? activeContent;

    [ObservableProperty]
    private bool isPaneOpen;

    [ObservableProperty]
    private bool canTogglePane;
    public WorkspaceConnectionManager Connections { get; }
    public IReadOnlyList<ShellDestination> Navigation { get; }
    public IReadOnlyList<ShellDestination> Footer { get; } = [new("settings", "Settings", UniversalSymbol.Settings)];
    public OperationsRunnerViewModel Operations { get; }
    public bool CanRunOperations { get; }
    public string ConnectionSummary => workspace.IsRemote ? Connections.Username : "Local workspace";
    public string OperationsShortcut { get; } =
        OperatingSystem.IsMacOS() ? "Run an operation (⌘K)" : "Run an operation (Ctrl+K)";

    public ShellWorkspaceViewModel(
        WorkspaceConnectionManager connections,
        DesktopHostServices hostServices,
        DesktopAppearance appearance,
        RunDesktopOperation lifecycleRun
    )
        : base(connections.Current!.Services.GetRequiredService<RunDesktopOperation>())
    {
        Connections = connections;
        this.hostServices = hostServices;
        this.appearance = appearance;
        this.lifecycleRun = lifecycleRun;
        workspace = connections.Current!;
        run = workspace.Services.GetRequiredService<RunDesktopOperation>();
        views = workspace.Services.GetRequiredService<DesktopWorkspaceViews>();
        var runtime = workspace.Services.GetService<PluginRuntime>();
        Navigation = workspace
            .Services.GetServices<DesktopModuleDescriptor>()
            .Where(module =>
                (runtime is null || runtime.IsActive(module.PluginId))
                && (!workspace.IsRemote || module.Options.SupportsRemote)
                && DesktopAccess.Allows(connections, module.Options.RequiredReadResource)
            )
            .OrderBy(module => module.Options.Order)
            .ThenBy(module => module.PluginId, StringComparer.Ordinal)
            .ThenBy(module => module.Id, StringComparer.Ordinal)
            .Select(module => new ShellDestination(module.Key, module.Title, module.Options.Icon, module))
            .ToArray();
        CanRunOperations = DesktopAccess.Allows(connections, ResourceUri.SystemControl("operations"), AccessMode.Write);
        Operations = new(
            workspace.Services.GetRequiredService<CapabilityCatalog>(),
            run,
            hostServices.NotifyChangedAsync
        );
    }

    internal Task RefreshAsync(IReadOnlySet<string> groups) => views.RefreshAsync(groups);

    public void Initialize() => SelectedDestination = Navigation.Count == 0 ? Footer[0] : Navigation[0];

    partial void OnSelectedDestinationChanged(ShellDestination? value) => NavigateCommand.Execute(value);

    public Task<bool> NavigateToAsync(string moduleId)
    {
        var target = Navigation.FirstOrDefault(item => string.Equals(item.Key, moduleId, StringComparison.Ordinal));
        if (target is null)
            return Task.FromResult(false);
        SelectedDestination = target;
        return Task.FromResult(true);
    }

    public void ShowSettings() => SelectedDestination = Footer[0];

    public void TogglePane() => IsPaneOpen = !IsPaneOpen;

    [RelayCommand(CanExecute = nameof(CanRunOperations))]
    private Task OpenOperationsAsync() => hostServices.ShowOperationsAsync(Operations);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task NavigateAsync(ShellDestination? destination) =>
        ExecuteTrackedAsync(async _ =>
        {
            if (destination is null)
                return;
            var view = await views.ResolveAsync(destination.Key, () =>
                destination.Module is { } module ? module.Create(workspace.Services) : CreateSettings()
            );
            if (SelectedDestination == destination && Connections.State == WorkspaceConnectionState.Connected)
                ActiveContent = view;
        });

    private SettingsWorkspaceView CreateSettings()
    {
        var runtime = workspace.Services.GetService<PluginRuntime>();
        var extensions = workspace
            .Services.GetServices<DesktopSettingsSectionDescriptor>()
            .Where(section =>
                (runtime is null || runtime.IsActive(section.PluginId))
                && (!workspace.IsRemote || section.Options.SupportsRemote)
                && DesktopAccess.Allows(Connections, section.Options.RequiredReadResource)
            )
            .ToArray();
        var model = new SettingsWorkspaceViewModel(
            workspace.Host,
            Connections,
            appearance,
            hostServices.Platform,
            hostServices,
            hostServices.Toasts,
            run,
            lifecycleRun,
            Operations,
            extensions
        );
        views.Own(model);
        if (Navigation.Count == 0)
            model.SelectSection("plugins");
        return new SettingsWorkspaceView { DataContext = model };
    }

    [RelayCommand]
    private Task ReconnectAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            await Connections.ReconnectAsync(token);
            hostServices.Toasts.Show("Connected to the workspace.", ToastSeverity.Success);
        });
}
