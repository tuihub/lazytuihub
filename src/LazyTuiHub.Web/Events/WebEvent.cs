namespace LazyTuiHub.Web;

internal sealed record WebEvent(string PluginId, string Type, object? Payload, DateTimeOffset Timestamp);
