using CommunityToolkit.Mvvm.ComponentModel;
using LazyTuiHub.Interaction;

namespace LazyTuiHub.Desktop.Settings.Developer;

public sealed partial class BooleanOperationParameter(CapabilityParameter parameter)
    : OperationParameterViewModel(parameter)
{
    [ObservableProperty]
    private bool? isChecked = parameter.Optional ? null : false;

    public override string? Serialize() => IsChecked?.ToString().ToLowerInvariant();

    public override void SetValue(string? value) => IsChecked = bool.TryParse(value, out var parsed) ? parsed : null;
}
