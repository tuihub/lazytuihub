using LazyTuiHub.Framework;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record CalendarEventRecord(
    string Id,
    string AccountId,
    string CalendarId,
    string IcalUid,
    string RecurrenceId,
    string Summary,
    string Description,
    string Location,
    string Uri,
    bool AllDay,
    bool Approximate,
    DateTimeOffset? StartTime,
    DateTimeOffset? EndTime,
    DateOnly? StartDate,
    DateOnly? EndDate,
    string TimeZone,
    string RecurrenceRule,
    IReadOnlyList<DateTimeOffset> ExceptionTimes,
    CalendarEventConfirmation Confirmation,
    IReadOnlyList<string> Categories,
    int Priority,
    string RemoteHref,
    string RemoteEtag,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
)
{
    public DataReference Reference => new("calendar.event", Id, AccountId);
}
