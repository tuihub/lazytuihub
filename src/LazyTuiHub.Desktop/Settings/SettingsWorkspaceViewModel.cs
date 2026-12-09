using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Desktop.Connection;
using LazyTuiHub.Desktop.Settings.Developer;
using LazyTuiHub.Desktop.Settings.General;
using LazyTuiHub.Desktop.Settings.Plugins;
using LazyTuiHub.Desktop.Settings.Storage;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LazyTuiHub.Desktop.Settings;

public sealed partial class SettingsWorkspaceViewModel : DesktopViewModel, IWorkspaceViewModel, IDisposable
{
    private readonly HashSet<object> initialized = [];

    public SettingsWorkspaceViewModel(
        IHost host,
        WorkspaceConnectionManager connections,
        DesktopAppearance appearance,
        IDesktopPlatformService platform,
        IDesktopConfirmationService confirmation,
        IToastService toasts,
        RunDesktopOperation run,
        RunDesktopOperation lifecycleRun,
        OperationsRunnerViewModel operations,
        IEnumerable<DesktopSettingsSectionDescriptor> extensions
    )
        : base(run)
    {
        var services = host.Services;
        var access = services.GetService<ResourceAccess>();
        var control = ResourceUri.SystemControl("operations");
        var canManage = access?.Allows(control, AccessMode.Write)
            ?? connections.Identity?.Grants.Any(grant => grant.CanWrite && ResourceUri.Covers(grant.Uri, control))
                == true;
        var sections = new List<SettingsSection>
        {
            new(
                "workspace",
                "Workspace & account",
                "General",
                UniversalSymbol.Account,
                () => new WorkspaceAccountSectionViewModel(connections, platform, confirmation, toasts, lifecycleRun),
                true
            ),
            new("appearance", "Appearance", "General", UniversalSymbol.Settings, () =>
                new AppearanceSectionViewModel(appearance, run)
            ),
        };
        if (canManage && !connections.IsRemote)
        {
            sections.Add(
                new(
                    "plugins",
                    "Plugins",
                    "Advanced",
                    UniversalSymbol.Plugin,
                    () => new PluginsSettingsViewModel(services.GetRequiredService<PluginOperations>(), run),
                    true
                )
            );
            sections.Add(
                new("storage", "Storage & retention", "Advanced", UniversalSymbol.Storage, () =>
                    new StorageRetentionViewModel(
                        services.GetRequiredService<PluginRuntime>(),
                        access!,
                        run,
                        confirmation,
                        toasts
                    )
                )
            );
        }
        if (canManage)
            sections.Add(
                new(
                    "developer",
                    "Developer & automation",
                    "Advanced",
                    UniversalSymbol.Terminal,
                    () => new DeveloperSettingsViewModel(services.GetService<WorkflowOperations>(), operations, run),
                    connections.IsRemote
                )
            );
        var firstExtension = true;
        foreach (
            var extension in extensions
                .OrderBy(item => item.Options.Order)
                .ThenBy(item => item.PluginId, StringComparer.Ordinal)
        )
        {
            sections.Add(
                new(
                    extension.Key,
                    extension.Title,
                    "Extensions",
                    extension.Options.Icon,
                    () => extension.Create(services),
                    firstExtension
                )
            );
            firstExtension = false;
        }
        Sections = sections;
        selectedSection = sections[0];
    }

    public IReadOnlyList<SettingsSection> Sections { get; }

    [ObservableProperty]
    private object? activeContent;

    [ObservableProperty]
    private SettingsSection selectedSection;

    partial void OnSelectedSectionChanged(SettingsSection value) => InitializeSelectedCommand.Execute(null);

    public void SelectSection(string id)
    {
        if (Sections.FirstOrDefault(section => string.Equals(section.Id, id, StringComparison.Ordinal)) is { } section)
            SelectedSection = section;
    }

    public Task InitializeAsync() => InitializeSelectedCommand.ExecuteAsync(null);

    [RelayCommand]
    private Task InitializeSelectedAsync() =>
        ExecuteTrackedAsync(async _ =>
        {
            ActiveContent = null;
            ActiveContent = SelectedSection.Content;
            var content = ViewModel(ActiveContent);
            if (content is IWorkspaceViewModel model && initialized.Add(model))
                await model.InitializeAsync();
        });

    public async Task RefreshAsync(IReadOnlySet<string> changedGroups)
    {
        foreach (var section in Sections)
            if (section.CreatedContent is { } content && ViewModel(content) is IWorkspaceRefreshable model)
                await model.RefreshAsync(changedGroups);
    }

    private static object? ViewModel(object content) => content is Control control ? control.DataContext : content;

    public void Dispose()
    {
        foreach (var section in Sections)
            if (section.CreatedContent is IDisposable disposable)
                disposable.Dispose();
    }
}
