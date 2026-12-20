using System.Text.Json;

namespace LazyTuiHub.Sdk;

public static class WorkflowJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web) { WriteIndented = true };
}
