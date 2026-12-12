namespace LazyTuiHub.Plugin.TuiHub.Calendar;

public sealed record PluginCalendarSpec(
    string OwnerPluginId,
    string ExternalCalendarKey,
    string DisplayName,
    IReadOnlyDictionary<string, string>? LocalizedTitles = null,
    string Description = "",
    string Color = "",
    string TimeZone = "UTC"
);
