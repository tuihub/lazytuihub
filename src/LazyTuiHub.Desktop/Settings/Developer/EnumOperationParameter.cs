using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using LazyTuiHub.Interaction;

namespace LazyTuiHub.Desktop.Settings.Developer;

public sealed partial class EnumOperationParameter : OperationParameterViewModel
{
    public IReadOnlyList<OperationEnumChoice> Choices { get; }

    [ObservableProperty]
    private OperationEnumChoice? selected;

    public EnumOperationParameter(CapabilityParameter parameter)
        : base(parameter)
    {
        Choices = Enum.GetValues(parameter.ValueType)
            .Cast<object>()
            .Select(value => new OperationEnumChoice(
                value.ToString()!,
                JsonSerializer.Serialize(value, parameter.ValueType)
            ))
            .ToArray();
    }

    public override string? Serialize() => Selected?.Value;

    public override void SetValue(string? value) =>
        Selected = Choices.FirstOrDefault(choice =>
            string.Equals(choice.Value, value, StringComparison.Ordinal)
            || string.Equals(choice.Title, value, StringComparison.Ordinal)
        );
}
