using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Desktop.Settings.Developer;

public sealed partial class WorkflowsSettingsViewModel : DesktopViewModel, IWorkspaceViewModel
{
    private readonly WorkflowOperations workflows;
    private readonly Action<string> openRunner;

    public WorkflowsSettingsViewModel(WorkflowOperations workflows, RunDesktopOperation run, Action<string> openRunner)
        : base(run)
    {
        this.workflows = workflows;
        this.openRunner = openRunner;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountSummary))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private IReadOnlyList<PipelineDefinition> definitions = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyCanExecuteChangedFor(nameof(OpenRunnerCommand))]
    private PipelineDefinition? selected;

    [ObservableProperty]
    private string plan = string.Empty;

    [ObservableProperty]
    private string definition = string.Empty;

    [ObservableProperty]
    private string planStatus = "Select a saved workflow.";

    [ObservableProperty]
    private string selectedTab = "Execution plan";

    [ObservableProperty]
    private bool isDetailOpen;

    public IReadOnlyList<string> Tabs { get; } = ["Execution plan", "Definition"];
    public bool ShowsPlan => string.Equals(SelectedTab, "Execution plan", StringComparison.Ordinal);
    public string CountSummary => $"{Definitions.Count} saved workflows";
    public bool IsEmpty => Definitions.Count == 0;
    public bool HasSelection => Selected is not null;

    public Task InitializeAsync() => RefreshCommand.ExecuteAsync(null);

    partial void OnSelectedTabChanged(string value) => OnPropertyChanged(nameof(ShowsPlan));

    partial void OnSelectedChanged(PipelineDefinition? value)
    {
        IsDetailOpen = value is not null;
        DescribeCommand.Execute(value);
    }

    private void Reload()
    {
        var selectedName = Selected?.Name;
        Definitions = workflows.Saved();
        var selectedDefinition = Definitions.FirstOrDefault(item =>
            string.Equals(item.Name, selectedName, StringComparison.Ordinal)
        );
        if (selectedDefinition is null && Definitions.Count > 0)
            selectedDefinition = Definitions[0];
        Selected = selectedDefinition;
    }

    [RelayCommand]
    private Task DescribeAsync(PipelineDefinition? selectedDefinition) =>
        ExecuteTrackedAsync(async token =>
        {
            Plan = Definition = string.Empty;
            if (selectedDefinition is null)
            {
                PlanStatus = "No saved workflows.";
                return;
            }
            PlanStatus = "Planning…";
            Definition = JsonSerializer.Serialize(selectedDefinition, PipelineStore.JsonOptions);
            WorkflowDescription description;
            try
            {
                description = await workflows.Describe(selectedDefinition.Name, token);
            }
            catch
            {
                PlanStatus = "Plan unavailable";
                throw;
            }
            if (!ReferenceEquals(Selected, selectedDefinition))
                return;
            PlanStatus = description.Executable ? "Ready to execute" : "Cannot execute";
            Plan = description.Executable
                ? DescribePlan(description.ExecutablePlan())
                : string.Join(
                    Environment.NewLine,
                    description.Problems.Select(problem =>
                        $"{problem.NodeId}: {problem.NodeType} · plugin {problem.PluginId ?? "unknown"} · {problem.Reason}"
                    )
                );
        });

    private static string DescribePlan(PipelinePlan plan) =>
        string.Join(
            Environment.NewLine,
            plan.Nodes.Select(node =>
                $"{node.Definition.Id} · {node.Descriptor.Type} · {string.Join(" → ", node.Candidates)}"
            )
        )
        + Environment.NewLine
        + Environment.NewLine
        + string.Join(
            Environment.NewLine,
            plan.Connections.Select(edge => $"{edge.Source}.{edge.SourcePort} → {edge.Target}.{edge.TargetPort}")
        );

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void OpenRunner() => openRunner(Selected!.Name);

    [RelayCommand]
    private Task RefreshAsync() =>
        ExecuteTrackedAsync(async _ =>
        {
            Reload();
            if (DescribeCommand.ExecutionTask is { } description)
                await description;
        });

    public Task RefreshAsync(IReadOnlySet<string> changedGroups) =>
        changedGroups.Contains("workflow") ? RefreshCommand.ExecuteAsync(null) : Task.CompletedTask;
}
