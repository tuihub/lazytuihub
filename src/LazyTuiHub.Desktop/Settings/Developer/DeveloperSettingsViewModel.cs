using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Desktop.Settings.Developer;

public sealed partial class DeveloperSettingsViewModel : DesktopViewModel, IWorkspaceViewModel
{
    public DeveloperSettingsViewModel(
        WorkflowOperations? workflows,
        OperationsRunnerViewModel operations,
        RunDesktopOperation run
    )
        : base(run)
    {
        Operations = operations;
        Workflows = workflows is null ? null : new(workflows, run, OpenWorkflow);
        Tabs = workflows is null ? ["Operations Runner"] : ["Workflows", "Operations Runner"];
        selectedTab = Tabs[0];
    }

    public WorkflowsSettingsViewModel? Workflows { get; }
    public OperationsRunnerViewModel Operations { get; }
    public IReadOnlyList<string> Tabs { get; }
    public object ActiveContent =>
        string.Equals(SelectedTab, "Workflows", StringComparison.Ordinal) ? Workflows! : Operations;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveContent))]
    private string selectedTab;

    partial void OnSelectedTabChanged(string value) => InitializeSelectedCommand.Execute(null);

    public Task InitializeAsync() => InitializeSelectedCommand.ExecuteAsync(null);

    [RelayCommand]
    private Task InitializeSelectedAsync() =>
        ExecuteTrackedAsync(async _ =>
        {
            if (ActiveContent is IWorkspaceViewModel model)
                await model.InitializeAsync();
        });

    private void OpenWorkflow(string name)
    {
        Operations.SelectOperation(
            "workflow",
            "run",
            new Dictionary<string, string>(StringComparer.Ordinal) { ["pipeline-name"] = name }
        );
        SelectedTab = "Operations Runner";
    }

    public async Task RefreshAsync(IReadOnlySet<string> changedGroups)
    {
        if (Workflows is not null)
            await Workflows.RefreshAsync(changedGroups);
    }
}
