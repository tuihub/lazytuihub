namespace LazyTuiHub.Sdk;

[AttributeUsage(AttributeTargets.Method)]
public sealed class CapabilityAttribute(string description) : Attribute
{
    public string Description { get; } = description;
    public string? DataLossNotice { get; init; }
}
