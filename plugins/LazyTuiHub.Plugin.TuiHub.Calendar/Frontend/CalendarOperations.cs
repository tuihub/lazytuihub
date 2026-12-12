using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugin.TuiHub.Calendar.Api;
using ProtoCalendar = LazyTuiHub.Api.Calendar.V1.Calendar;
using ProtoEvent = LazyTuiHub.Api.Calendar.V1.CalendarEvent;

namespace LazyTuiHub.Plugin.TuiHub.Calendar.Frontend;

internal sealed class CalendarOperations(ICalendarApi api)
{
    [Capability("Check calendar workspace write permissions.")]
    public Task<CheckCalendarAccessResponse> Access(CancellationToken token) =>
        api.CheckCalendarAccessAsync(new(), token);

    [Capability("List calendars in this workspace.")]
    public Task<ListCalendarsResponse> Calendars(CancellationToken token, string pageToken = "") =>
        api.ListCalendarsAsync(new() { PageToken = pageToken }, token);

    [Capability("Create a local calendar.")]
    public Task<ProtoCalendar> Create(
        string displayName,
        CancellationToken token,
        string color = "#2563eb",
        string timeZone = "UTC",
        string description = ""
    ) =>
        api.CreateCalendarAsync(
            new()
            {
                Calendar = new()
                {
                    DisplayName = displayName,
                    Color = color,
                    TimeZone = timeZone,
                    Description = description,
                    Visible = true,
                },
                RequestId = Guid.NewGuid().ToString("D"),
            },
            token
        );

    [Capability("Subscribe to a remote .ics or webcal:// calendar URL.")]
    public Task<SubscribeCalendarResponse> Subscribe(
        string subscriptionUri,
        CancellationToken token,
        string displayName = "",
        string color = "#0f766e",
        string timeZone = "UTC"
    ) =>
        api.SubscribeCalendarAsync(
            new()
            {
                SubscriptionUri = subscriptionUri,
                DisplayName = displayName,
                Color = color,
                TimeZone = timeZone,
                RequestId = Guid.NewGuid().ToString("D"),
            },
            token
        );

    [Capability("Refresh a remote subscription or active CalDAV calendar.")]
    public Task<RefreshCalendarResponse> Refresh(string name, CancellationToken token) =>
        api.RefreshCalendarAsync(new() { Name = name }, token);

    [Capability(
        "Delete a calendar.",
        DataLossNotice = "Deleting with force=true permanently removes all stored events inside this calendar."
    )]
    public Task Delete(string name, CancellationToken token, bool force = false) =>
        api.DeleteCalendarAsync(new() { Name = name, Force = force }, token);

    [Capability("Export a calendar as RFC 5545 .ics content.")]
    public Task<ExportCalendarIcsResponse> ExportIcs(string name, CancellationToken token) =>
        api.ExportCalendarIcsAsync(new() { Name = name }, token);

    [Capability("Import RFC 5545 .ics content into a local calendar.")]
    public Task<ImportCalendarIcsResponse> ImportIcs(
        string name,
        string icsContent,
        CancellationToken token,
        bool replaceExisting = false
    ) =>
        api.ImportCalendarIcsAsync(
            new()
            {
                Name = name,
                IcsContent = icsContent,
                ReplaceExisting = replaceExisting,
            },
            token
        );

    [Capability("List stored events in one calendar.")]
    public Task<ListCalendarEventsResponse> Events(string calendar, CancellationToken token, string pageToken = "") =>
        api.ListCalendarEventsAsync(new() { Parent = calendar, PageToken = pageToken }, token);

    [Capability("Create an event in a local or writable CalDAV calendar.")]
    public Task<ProtoEvent> CreateEvent(
        string calendar,
        string summary,
        string startIso,
        CancellationToken token,
        string endIso = "",
        bool allDay = false,
        string semanticKind = "SCHEDULE",
        string importance = "",
        string recurrenceRule = "",
        string timeZone = "UTC"
    )
    {
        var ev = new ProtoEvent
        {
            Summary = summary,
            AllDay = allDay,
            TimeZone = timeZone,
            RecurrenceRule = recurrenceRule,
            SemanticKind = ParseKind(semanticKind),
            Importance = ParseImportance(importance),
        };
        if (allDay)
        {
            var startDate = DateOnly.ParseExact(startIso, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var endDate = string.IsNullOrWhiteSpace(endIso)
                ? startDate.AddDays(1)
                : DateOnly.ParseExact(endIso, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            ev.StartDate = new()
            {
                Year = startDate.Year,
                Month = startDate.Month,
                Day = startDate.Day,
            };
            ev.EndDate = new()
            {
                Year = endDate.Year,
                Month = endDate.Month,
                Day = endDate.Day,
            };
        }
        else
        {
            var start = DateTimeOffset.Parse(startIso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            var end = string.IsNullOrWhiteSpace(endIso)
                ? start
                : DateTimeOffset.Parse(endIso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            ev.StartTime = Timestamp.FromDateTimeOffset(start);
            ev.EndTime = Timestamp.FromDateTimeOffset(end);
        }

        return api.CreateCalendarEventAsync(
            new()
            {
                Parent = calendar,
                CalendarEvent = ev,
                RequestId = Guid.NewGuid().ToString("D"),
            },
            token
        );
    }

    [Capability("Query expanded calendar occurrences within an ISO-8601 time window.")]
    public Task<QueryOccurrencesResponse> Occurrences(
        string rangeStartIso,
        string rangeEndIso,
        CancellationToken token,
        string viewerTimeZone = "UTC",
        string query = ""
    ) =>
        api.QueryOccurrencesAsync(
            new()
            {
                RangeStartTime = Timestamp.FromDateTimeOffset(
                    DateTimeOffset.Parse(rangeStartIso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
                ),
                RangeEndTime = Timestamp.FromDateTimeOffset(
                    DateTimeOffset.Parse(rangeEndIso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
                ),
                ViewerTimeZone = viewerTimeZone,
                Query = query,
            },
            token
        );

    [Capability("Connect a CalDAV account and run initial calendar discovery and sync.")]
    public Task<ConnectCalDavAccountResponse> ConnectCaldav(
        string serverUri,
        SecretInput secret,
        CancellationToken token,
        string username = "",
        string authMode = "BASIC",
        string displayName = ""
    ) =>
        api.ConnectCalDavAccountAsync(
            new()
            {
                ServerUri = serverUri,
                Username = username,
                Secret = secret.Read(),
                AuthMode = authMode.Equals("BEARER", StringComparison.OrdinalIgnoreCase)
                    ? CalDavAuthMode.Bearer
                    : CalDavAuthMode.Basic,
                DisplayName = displayName,
            },
            token
        );

    [Capability("List configured CalDAV account connections.")]
    public Task<ListCalDavConnectionsResponse> ListCaldav(CancellationToken token, string pageToken = "") =>
        api.ListCalDavConnectionsAsync(new() { PageToken = pageToken }, token);

    [Capability("Synchronize a CalDAV account connection.")]
    public Task<SyncCalDavConnectionResponse> SyncCaldav(string name, CancellationToken token, bool force = false) =>
        api.SyncCalDavConnectionAsync(new() { Name = name, Force = force }, token);

    [Capability(
        "Disconnect a CalDAV account connection and wipe stored credentials.",
        DataLossNotice = "Stored CalDAV credentials are wiped. Set deleteCalendars=true to also delete synced calendars."
    )]
    public Task<DisconnectCalDavConnectionResponse> DisconnectCaldav(
        string name,
        CancellationToken token,
        bool deleteCalendars = false
    ) => api.DisconnectCalDavConnectionAsync(new() { Name = name, DeleteCalendars = deleteCalendars }, token);

    private static EventSemanticKind ParseKind(string value) =>
        value.Trim().ToUpperInvariant() switch
        {
            "RECORD" => EventSemanticKind.Record,
            "MILESTONE" => EventSemanticKind.Milestone,
            _ => EventSemanticKind.Schedule,
        };

    private static EventImportance ParseImportance(string value) =>
        value.Trim().ToUpperInvariant() switch
        {
            "LOW" => EventImportance.Low,
            "NORMAL" => EventImportance.Normal,
            "HIGH" => EventImportance.High,
            "LANDMARK" => EventImportance.Landmark,
            _ => EventImportance.Unspecified,
        };
}
