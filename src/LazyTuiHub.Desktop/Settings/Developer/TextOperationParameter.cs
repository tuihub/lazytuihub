using CommunityToolkit.Mvvm.ComponentModel;
using LazyTuiHub.Interaction;

namespace LazyTuiHub.Desktop.Settings.Developer;

public partial class TextOperationParameter(CapabilityParameter parameter) : OperationParameterViewModel(parameter)
{
    [ObservableProperty]
    private string text = string.Empty;

    public override string? Serialize() => string.IsNullOrEmpty(Text) ? null : Text;

    public override void SetValue(string? value) => Text = value ?? string.Empty;
}
