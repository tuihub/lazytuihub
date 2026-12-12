namespace LazyTuiHub.Web;

public sealed record WebEvent(string PluginId, string Type, object? Payload, DateTimeOffset Timestamp);
