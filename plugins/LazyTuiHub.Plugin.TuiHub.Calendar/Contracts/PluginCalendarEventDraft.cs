namespace LazyTuiHub.Plugin.TuiHub.Calendar;

public sealed record PluginCalendarEventDraft(
    string Uid,
    string Summary,
    bool AllDay = false,
    DateTimeOffset? StartTime = null,
    DateTimeOffset? EndTime = null,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    string TimeZone = "UTC",
    string Description = "",
    string Location = "",
    string Uri = "",
    string RecurrenceRule = "",
    IReadOnlyList<DateTimeOffset>? ExceptionTimes = null,
    string RecurrenceId = "",
    CalendarEventConfirmation Confirmation = CalendarEventConfirmation.Confirmed,
    IReadOnlyList<string>? Categories = null,
    int Priority = 0,
    CalendarEventKind SemanticKind = CalendarEventKind.Schedule,
    CalendarEventImportance Importance = CalendarEventImportance.Unspecified,
    string Badge = "",
    PluginEventTarget? Target = null,
    IReadOnlyDictionary<string, string>? Attributes = null,
    string OwnerPluginId = ""
);
