using LazyTuiHub.Api.Calendar.V1;
using Microsoft.AspNetCore.DataProtection;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed class CalDavSyncService(CalendarStore store, CalDavClient client, IDataProtectionProvider protection)
{
    private const string ProtectorScope = "LazyTuiHub.Calendar.CalDav";

    public async Task<(CalDavConnectionRecord Connection, IReadOnlyList<CalendarRecord> Calendars)> ConnectAsync(
        ConnectCalDavAccountRequest request,
        CancellationToken token
    )
    {
        var serverUri = CalendarSemantics.NormalizeCalDavUri(request.ServerUri);
        var secret = request.Secret ?? string.Empty;
        if (string.IsNullOrEmpty(secret))
            throw CalendarException.InvalidArgument("MISSING_SECRET", "Provide a CalDAV password or Bearer token.");
        var authMode = request.AuthMode == CalDavAuthMode.Unspecified ? CalDavAuthMode.Basic : request.AuthMode;
        var username = request.Username?.Trim() ?? string.Empty;
        var credentials = new CalDavCredentials(authMode, username, secret);

        var discovery = await client.DiscoverAsync(serverUri, credentials, token);

        var connectionId = Guid.NewGuid().ToString("D");
        var protector = protection.CreateProtector(ProtectorScope, store.CurrentAccount, connectionId);
        var protectedSecret = protector.Protect(secret);
        var displayName = ResolveConnectionDisplayName(request.DisplayName, username, serverUri);

        store.CreateCalDavConnection(
            connectionId,
            displayName,
            serverUri.AbsoluteUri,
            discovery.CalendarHomeUri,
            authMode,
            username,
            protectedSecret
        );

        var syncedCalendars = new List<CalendarRecord>(discovery.Calendars.Count);
        foreach (var discovered in discovery.Calendars)
        {
            var cal = store.UpsertCalDavCalendar(connectionId, discovered);
            await SyncCalendarCoreAsync(cal, discovered, credentials, force: true, token);
            syncedCalendars.Add(store.GetCalendar(cal.Id));
        }

        store.RecordCalDavConnectionSync(connectionId, string.Empty);
        var refreshedConn = store.GetCalDavConnection(connectionId);
        return (refreshedConn, syncedCalendars);
    }

    public async Task<(
        CalDavConnectionRecord Connection,
        int SyncedCalendars,
        int ProcessedEvents
    )> SyncConnectionAsync(string connectionId, bool force, CancellationToken token)
    {
        var conn = store.GetCalDavConnection(connectionId);
        var credentials = UnprotectCredentials(conn);
        var syncedCount = 0;
        var processedEvents = 0;

        try
        {
            var discovery = await client.DiscoverAsync(new Uri(conn.ServerUri), credentials, token);
            foreach (var discovered in discovery.Calendars)
            {
                var cal = store.UpsertCalDavCalendar(conn.Id, discovered);
                var (upserted, removed) = await SyncCalendarCoreAsync(cal, discovered, credentials, force, token);
                syncedCount++;
                processedEvents += upserted + removed;
            }
            store.RecordCalDavConnectionSync(conn.Id, string.Empty);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            store.RecordCalDavConnectionSync(conn.Id, error.Message);
            throw;
        }

        return (store.GetCalDavConnection(conn.Id), syncedCount, processedEvents);
    }

    public async Task<(CalendarRecord Calendar, int Upserted, int Removed)> RefreshCalendarAsync(
        CalendarRecord calendar,
        bool force,
        CancellationToken token
    )
    {
        if (string.IsNullOrEmpty(calendar.CalDavConnectionId) || string.IsNullOrEmpty(calendar.RemoteUri))
            throw CalendarException.FailedPrecondition(
                "CALDAV_DISCONNECTED",
                "This CalDAV calendar is disconnected and cannot be refreshed."
            );

        var conn = store.GetCalDavConnection(calendar.CalDavConnectionId);
        var credentials = UnprotectCredentials(conn);
        try
        {
            var meta = await client.FetchCalendarMetadataAsync(new Uri(calendar.RemoteUri), credentials, token);
            var (upserted, removed) = await SyncCalendarCoreAsync(calendar, meta, credentials, force, token);
            return (store.GetCalendar(calendar.Id), upserted, removed);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            store.RecordCalendarSyncError(calendar.Id, error.Message);
            throw;
        }
    }

    public async Task<CalDavPutResult> PushCreateEventAsync(
        CalendarRecord calendar,
        CalendarEventRecord candidate,
        CancellationToken token
    )
    {
        var credentials = RequireWritableConnectionCredentials(calendar);
        var eventUri = BuildEventResourceUri(calendar.RemoteUri, candidate.IcalUid);
        var ics = IcsCodec.SerializeSingleEvent(candidate);
        return await client.PutEventAsync(eventUri, ics, ifMatchEtag: null, ifNoneMatchAny: true, credentials, token);
    }

    public async Task<CalDavPutResult> PushUpdateEventAsync(
        CalendarRecord calendar,
        CalendarEventRecord current,
        CalendarEventRecord updated,
        CancellationToken token
    )
    {
        var credentials = RequireWritableConnectionCredentials(calendar);
        var targetUri = !string.IsNullOrEmpty(current.RemoteHref)
            ? new Uri(current.RemoteHref)
            : BuildEventResourceUri(calendar.RemoteUri, updated.IcalUid);
        var ifMatch = !string.IsNullOrEmpty(current.RemoteEtag) ? current.RemoteEtag : null;
        var ics = IcsCodec.SerializeSingleEvent(updated);
        return await client.PutEventAsync(
            targetUri,
            ics,
            ifMatchEtag: ifMatch,
            ifNoneMatchAny: false,
            credentials,
            token
        );
    }

    public async Task PushDeleteEventAsync(
        CalendarRecord calendar,
        CalendarEventRecord current,
        CancellationToken token
    )
    {
        var credentials = RequireWritableConnectionCredentials(calendar);
        var targetUri = !string.IsNullOrEmpty(current.RemoteHref)
            ? new Uri(current.RemoteHref)
            : BuildEventResourceUri(calendar.RemoteUri, current.IcalUid);
        var ifMatch = !string.IsNullOrEmpty(current.RemoteEtag) ? current.RemoteEtag : null;
        await client.DeleteEventAsync(targetUri, ifMatch, credentials, token);
    }

    private async Task<(int Upserted, int Removed)> SyncCalendarCoreAsync(
        CalendarRecord calendar,
        CalDavDiscoveredCalendar meta,
        CalDavCredentials credentials,
        bool force,
        CancellationToken token
    )
    {
        try
        {
            if (
                !force
                && !string.IsNullOrEmpty(meta.Ctag)
                && string.Equals(meta.Ctag, calendar.RemoteCtag, StringComparison.Ordinal)
            )
            {
                store.TouchCalDavCalendarSynced(calendar.Id, meta.Ctag, meta.DisplayName, meta.Color, meta.Writable);
                return (0, 0);
            }

            var remoteMeta = await client.ListEventEtagsAsync(new Uri(calendar.RemoteUri), credentials, token);
            var localEvents = store.ListEvents(calendar.Id);
            var localEtagsByHref = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var ev in localEvents.Where(e => !string.IsNullOrEmpty(e.RemoteHref)))
                localEtagsByHref[ev.RemoteHref] = ev.RemoteEtag;

            var remoteHrefs = new HashSet<string>(StringComparer.Ordinal);
            var hrefsToFetch = new List<string>();
            foreach (var item in remoteMeta)
            {
                remoteHrefs.Add(item.RemoteHref);
                if (
                    force
                    || string.IsNullOrEmpty(item.Etag)
                    || !localEtagsByHref.TryGetValue(item.RemoteHref, out var existingEtag)
                    || !string.Equals(existingEtag, item.Etag, StringComparison.Ordinal)
                )
                    hrefsToFetch.Add(item.RemoteHref);
            }

            var removedHrefs = localEtagsByHref.Keys.Where(href => !remoteHrefs.Contains(href)).ToArray();
            var fetched = await client.MultiGetEventsAsync(
                new Uri(calendar.RemoteUri),
                hrefsToFetch,
                credentials,
                token
            );

            var upserts = new List<(string RemoteHref, string RemoteEtag, PluginCalendarEventDraft Draft)>();
            foreach (var resource in fetched)
            {
                var parsed = IcsCodec.Parse(resource.IcsContent, calendar.TimeZone);
                foreach (var draft in parsed.Events)
                    upserts.Add((resource.RemoteHref, resource.Etag, draft));
            }

            return store.ApplyCalDavCalendarSnapshot(
                calendar.Id,
                meta.Ctag,
                meta.DisplayName,
                meta.Description,
                meta.Color,
                meta.Writable,
                upserts,
                removedHrefs
            );
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            store.RecordCalendarSyncError(calendar.Id, error.Message);
            throw;
        }
    }

    private CalDavCredentials RequireWritableConnectionCredentials(CalendarRecord calendar)
    {
        if (string.IsNullOrEmpty(calendar.CalDavConnectionId) || !calendar.RemoteWritable)
            throw CalendarException.FailedPrecondition(
                "CALENDAR_READ_ONLY",
                "This CalDAV calendar is read-only or disconnected."
            );
        var conn = store.GetCalDavConnection(calendar.CalDavConnectionId);
        return UnprotectCredentials(conn);
    }

    private CalDavCredentials UnprotectCredentials(CalDavConnectionRecord conn)
    {
        var protector = protection.CreateProtector(ProtectorScope, conn.AccountId, conn.Id);
        string secret;
        try
        {
            secret = protector.Unprotect(conn.ProtectedSecret);
        }
        catch (Exception error)
        {
            throw CalendarException.FailedPrecondition(
                "CALDAV_SECRET_UNAVAILABLE",
                $"Stored CalDAV credentials could not be decrypted: {error.Message}"
            );
        }
        return new(conn.AuthMode, conn.Username, secret);
    }

    private static string ResolveConnectionDisplayName(string? requested, string username, Uri serverUri)
    {
        if (!string.IsNullOrWhiteSpace(requested))
            return requested.Trim();
        if (!string.IsNullOrEmpty(username))
            return $"{username} ({serverUri.Host})";
        return serverUri.Host;
    }

    private static Uri BuildEventResourceUri(string collectionUri, string uid)
    {
        var builder = new UriBuilder(collectionUri);
        if (!builder.Path.EndsWith(Path.AltDirectorySeparatorChar))
            builder.Path += Path.AltDirectorySeparatorChar;
        builder.Path += $"{Uri.EscapeDataString(uid)}.ics";
        return builder.Uri;
    }
}
