using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Desktop.Settings.Plugins;

public sealed partial class PluginsSettingsViewModel : DesktopViewModel, IWorkspaceViewModel
{
    private readonly PluginOperations plugins;
    private readonly RunDesktopOperation run;

    public PluginsSettingsViewModel(PluginOperations plugins, RunDesktopOperation run)
        : base(run)
    {
        this.plugins = plugins;
        this.run = run;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountSummary))]
    [NotifyPropertyChangedFor(nameof(RestartRequired))]
    private IReadOnlyList<PluginSettingsItemViewModel> items = [];

    public string? DiscoveryError => plugins.DiscoveryError;
    public string CountSummary =>
        $"{Items.Count(item => string.Equals(item.Activation, "active", StringComparison.Ordinal))} active · {Items.Count} installed";
    public bool RestartRequired => Items.Any(item => item.RequiresRestart);

    public Task InitializeAsync() => RefreshCommand.ExecuteAsync(null);

    private void Reload()
    {
        var previous = Items.ToDictionary(item => item.Id, StringComparer.Ordinal);
        Items = plugins
            .Status()
            .Select(plugin =>
            {
                if (previous.TryGetValue(plugin.Saved.Spec.Id, out var existing))
                {
                    existing.Refresh(plugin);
                    return existing;
                }
                return new PluginSettingsItemViewModel(plugin, plugins, run, () =>
                    OnPropertyChanged(nameof(RestartRequired))
                );
            })
            .ToArray();
    }

    [RelayCommand]
    private Task RefreshAsync() =>
        ExecuteTrackedAsync(_ =>
        {
            Reload();
            return Task.CompletedTask;
        });

    public Task RefreshAsync(IReadOnlySet<string> changedGroups) =>
        changedGroups.Contains("plugins") ? RefreshCommand.ExecuteAsync(null) : Task.CompletedTask;
}
