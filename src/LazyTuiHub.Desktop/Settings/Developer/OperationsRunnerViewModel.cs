using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Client;
using LazyTuiHub.Interaction;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Desktop.Settings.Developer;

public sealed partial class OperationsRunnerViewModel : DesktopViewModel
{
    private readonly CapabilityCatalog catalog;
    private readonly Func<IReadOnlySet<string>, Task> refresh;

    [ObservableProperty]
    private string query = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<Capability> operations = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    private Capability? selectedOperation;

    [ObservableProperty]
    private IReadOnlyList<OperationParameterViewModel> parameters = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    private bool dataLossConfirmed;

    [ObservableProperty]
    private string status = string.Empty;
    public ObservableCollection<string> Output { get; } = [];
    public string? DataLossNotice => SelectedOperation?.DataLossNotice;
    public string? Description => SelectedOperation?.Description;

    public OperationsRunnerViewModel(
        CapabilityCatalog catalog,
        RunDesktopOperation run,
        Func<IReadOnlySet<string>, Task> refresh
    )
        : base(run)
    {
        this.catalog = catalog;
        this.refresh = refresh;
        Find();
    }

    partial void OnQueryChanged(string value) => Find();

    partial void OnSelectedOperationChanged(Capability? value)
    {
        Parameters = value
            ?.Parameters.Where(parameter => parameter.IsInput)
            .Select(OperationParameterViewModel.Create)
            .ToArray()
            ?? [];
        DataLossConfirmed = false;
        Output.Clear();
        Status = string.Empty;
        ClearError();
        OnPropertyChanged(nameof(DataLossNotice));
        OnPropertyChanged(nameof(Description));
    }

    public void SelectOperation(string group, string action, IReadOnlyDictionary<string, string>? arguments = null)
    {
        Query = string.Empty;
        SelectedOperation = Operations.FirstOrDefault(item =>
            string.Equals(item.Group.Name, group, StringComparison.Ordinal)
            && string.Equals(item.Name, action, StringComparison.Ordinal)
        );
        foreach (var parameter in Parameters)
            parameter.SetValue(arguments?.GetValueOrDefault(parameter.Name));
    }

    public void RunWorkflow(string name) =>
        SelectOperation(
            "workflow",
            "run",
            new Dictionary<string, string>(StringComparer.Ordinal) { ["pipeline-name"] = name }
        );

    private void Find()
    {
        try
        {
            Operations = catalog
                .Groups.SelectMany(group => group.Actions)
                .Where(operation =>
                    operation.ToString().Contains(Query, StringComparison.OrdinalIgnoreCase)
                    || operation.Description.Contains(Query, StringComparison.OrdinalIgnoreCase)
                )
                .ToArray();
            if (SelectedOperation is null || !Operations.Contains(SelectedOperation))
                SelectedOperation = Operations.Count == 0 ? null : Operations[0];
        }
        catch (Exception error)
        {
            ErrorMessage = error.GetBaseException().Message;
            Operations = [];
        }
    }

    private bool CanRun() => SelectedOperation is not null && (DataLossNotice is null || DataLossConfirmed);

    [RelayCommand(IncludeCancelCommand = true, CanExecute = nameof(CanRun))]
    private Task RunAsync(CancellationToken cancellationToken)
    {
        var operation = SelectedOperation!;
        var values = Parameters
            .Select(parameter => (parameter.Name, Value: parameter.Serialize()))
            .Where(pair => pair.Value is not null)
            .ToDictionary(pair => pair.Name, pair => pair.Value!, StringComparer.Ordinal);
        foreach (var secret in Parameters.OfType<SecretOperationParameter>())
            secret.Text = string.Empty;
        return ExecuteTrackedAsync(
            async token =>
            {
                Output.Clear();
                Status = "Running…";
                var output = new InteractionOutput(
                    item => Dispatcher.UIThread.Invoke(() => Output.Add(OperationFormatting.Json(item))),
                    notice => Dispatcher.UIThread.Invoke(() => Output.Add(notice))
                );
                try
                {
                    var result = await Task.Run(
                        () =>
                            operation.InvokeAsync(
                                values.GetValueOrDefault,
                                key => values.GetValueOrDefault(key) ?? string.Empty,
                                output,
                                token
                            ),
                        token
                    );
                    if (result is IssuedSession issued)
                        Output.Add($"Signed in to {issued.Account}. Session expires {issued.Expires.ToLocalTime():g}.");
                    else if (result is not null)
                        Output.Add(
                            OperationFormatting.Json(
                                result is UnsuccessfulResult unsuccessful ? unsuccessful.Detail : result
                            )
                        );
                    Status = result is UnsuccessfulResult ? "Operation unsuccessful." : "Completed.";
                    if (result is not UnsuccessfulResult)
                        await refresh(new HashSet<string>(StringComparer.Ordinal) { operation.Group.Name });
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    Status = "Stopped.";
                }
                catch
                {
                    Status = "Failed.";
                    throw;
                }
                finally
                {
                    values.Clear();
                    DataLossConfirmed = false;
                }
            },
            cancellationToken
        );
    }
}
