using System.Text.Json.Serialization;
using LazyTuiHub.Ui;

namespace LazyTuiHub.Desktop.Mac;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(WorkspaceIntent))]
[JsonSerializable(typeof(WorkspaceState))]
internal sealed partial class WorkspaceJson : JsonSerializerContext;
