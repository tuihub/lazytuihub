namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record SubscriptionApplyResult(
    string CalendarId,
    int UpsertedCount,
    int RemovedCount,
    string Error = ""
);
