namespace LazyTuiHub.Plugin.TuiHub.Calendar;

public sealed record PluginCalendarUpsertBatch(
    PluginCalendarSpec Calendar,
    IReadOnlyList<PluginCalendarEventDraft> Events,
    bool PruneMissingEvents = false
);
