using LazyTuiHub.Api.Calendar.V1;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record CalDavConnectionRecord(
    string Id,
    string AccountId,
    string DisplayName,
    string ServerUri,
    string CalendarHomeUri,
    CalDavAuthMode AuthMode,
    string Username,
    string ProtectedSecret,
    DateTimeOffset? LastSyncTime,
    string LastSyncError,
    int CalendarCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);
