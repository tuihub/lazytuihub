namespace LazyTuiHub.Plugin.TuiHub.Calendar;

public sealed record CalendarSyncResult(string CalendarId, int UpsertedCount, int RemovedCount);
