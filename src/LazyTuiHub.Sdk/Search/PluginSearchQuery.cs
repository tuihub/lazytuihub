namespace LazyTuiHub.Sdk;

public sealed record PluginSearchQuery(string Text, int Limit, IPluginAvailability Availability);
