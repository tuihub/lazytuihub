using System.Text.Json.Serialization;

namespace LazyTuiHub.Desktop.Mac;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(WorkspaceIntent))]
[JsonSerializable(typeof(NativeScene))]
internal sealed partial class WorkspaceJson : JsonSerializerContext;
