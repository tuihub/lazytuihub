using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record CalendarRecord(
    string Id,
    string AccountId,
    CalendarSourceKind SourceKind,
    string UpstreamTitle,
    string UserTitleOverride,
    IReadOnlyDictionary<string, string> LocalizedTitles,
    string Description,
    string Color,
    string TimeZone,
    bool Visible,
    string SubscriptionUri,
    string OwnerPluginId,
    string ExternalCalendarKey,
    string CalDavConnectionId,
    string RemoteUri,
    string RemoteCtag,
    bool RemoteWritable,
    DateTimeOffset? LastSyncTime,
    string LastSyncError,
    int EventCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
)
{
    public DataReference Reference => new("calendar.calendar", Id, AccountId);

    public string ResolvedTitle => ResolveTitle();

    public bool IsEditableByUser =>
        SourceKind == CalendarSourceKind.Local
        || (SourceKind == CalendarSourceKind.Caldav && !string.IsNullOrEmpty(CalDavConnectionId) && RemoteWritable);

    private string ResolveTitle()
    {
        if (!string.IsNullOrWhiteSpace(UserTitleOverride))
            return UserTitleOverride;
        if (!string.IsNullOrWhiteSpace(UpstreamTitle))
            return UpstreamTitle;
        if (Uri.TryCreate(SubscriptionUri, UriKind.Absolute, out var subUri))
            return subUri.Host;
        if (Uri.TryCreate(RemoteUri, UriKind.Absolute, out var remoteUri))
            return remoteUri.Host;
        return ExternalCalendarKey;
    }
}
