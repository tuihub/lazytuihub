using CommunityToolkit.Mvvm.ComponentModel;
using LazyTuiHub.Interaction;

namespace LazyTuiHub.Desktop.Settings.Developer;

public abstract class OperationParameterViewModel(CapabilityParameter parameter) : ObservableObject
{
    public string Name => parameter.Name;
    public bool IsOptional => parameter.Optional;
    public string Label => parameter.Name.Replace('-', ' ') + (parameter.Optional ? " (optional)" : string.Empty);
    public abstract string? Serialize();
    public abstract void SetValue(string? value);

    internal static OperationParameterViewModel Create(CapabilityParameter parameter)
    {
        if (parameter.IsSecret)
            return new SecretOperationParameter(parameter);
        if (parameter.ValueType == typeof(bool))
            return new BooleanOperationParameter(parameter);
        return parameter.ValueType.IsEnum
            ? new EnumOperationParameter(parameter)
            : new TextOperationParameter(parameter);
    }
}
