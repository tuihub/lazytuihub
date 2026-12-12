namespace LazyTuiHub.Plugin.TuiHub.Calendar;

public sealed record PluginCalendarDeleteBatch(
    string OwnerPluginId,
    string ExternalCalendarKey,
    IReadOnlyList<string> Uids
);
