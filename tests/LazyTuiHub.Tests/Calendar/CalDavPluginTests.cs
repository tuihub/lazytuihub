using System.Net;
using Google.Protobuf.WellKnownTypes;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Interaction;
using LazyTuiHub.Plugin.TuiHub.Calendar.Api;
using LazyTuiHub.Plugin.TuiHub.Calendar.Frontend;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests.Calendar;

public sealed class CalDavPluginTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CalDavDiscoveryRedirectsPrivilegesIncrementalSyncWriteThroughAndDisconnect()
    {
        await using var mockDav = await MockCalDavServer.StartAsync(Token);
        var personal = new MockCalDavServer.MockCalendar("personal", "Work & Life", "#3B82F6FF", writable: true)
        {
            Description = "Primary CalDAV calendar",
            Ctag = "ctag-v1",
        };
        personal.Items["seed-1.ics"] = new(
            """
            BEGIN:VCALENDAR
            VERSION:2.0
            PRODID:-//Mock//EN
            BEGIN:VEVENT
            UID:seed-1@dav
            DTSTART:20261201T090000Z
            DTEND:20261201T100000Z
            SUMMARY:Initial Synced Event
            PRIORITY:3
            END:VEVENT
            END:VCALENDAR
            """,
            "\"etag-seed-1\""
        );
        personal.Items["seed-2.ics"] = new(
            """
            BEGIN:VCALENDAR
            VERSION:2.0
            PRODID:-//Mock//EN
            BEGIN:VEVENT
            UID:seed-2@dav
            DTSTART:20261202T090000Z
            DTEND:20261202T100000Z
            SUMMARY:Unchanged Event
            END:VEVENT
            END:VCALENDAR
            """,
            "\"etag-seed-2\""
        );
        var holidays = new MockCalDavServer.MockCalendar("holidays", "Public Holidays", "#10B981CC", writable: false)
        {
            Ctag = "ctag-hol-1",
        };
        var tasksOnly = new MockCalDavServer.MockCalendar("tasks", "Reminders", "#F59E0BFF", writable: true)
        {
            SupportsVEvent = false,
        };
        mockDav.Calendars["personal"] = personal;
        mockDav.Calendars["holidays"] = holidays;
        mockDav.Calendars["tasks"] = tasksOnly;

        using var workspace = new PluginWorkspace();
        await using var app = ApplicationHost.Create(["--urls=http://127.0.0.1:0", $"--database={workspace.Database}"]);
        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            ICalendarApi remote = new CalendarHttpClient(http);

            // 1. CLI capability exposes connect-caldav with SecretInput parameter
            var catalog = app.Services.GetRequiredService<CapabilityCatalog>();
            var connectAction = catalog.Get("calendar").Actions.Single(a => a.Name == "connect-caldav");
            Assert.True(connectAction.Parameters.Single(p => p.Name == "secret").IsSecret);

            // 2. Invalid credentials rejected with CALDAV_AUTH_FAILED and nothing persisted
            var authFail = await Assert.ThrowsAsync<CalendarApiException>(() =>
                remote.ConnectCalDavAccountAsync(
                    new()
                    {
                        ServerUri = mockDav.BaseUri.AbsoluteUri,
                        Username = "alice",
                        Secret = "wrong-password",
                    },
                    Token
                )
            );
            Assert.Equal((int)HttpStatusCode.Unauthorized, authFail.StatusCode);
            CalendarPluginTests.AssertErrorReason(authFail.Response, "CALDAV_AUTH_FAILED");
            Assert.Empty((await remote.ListCalDavConnectionsAsync(new(), Token)).CalDavConnections);

            // 3. Root URL triggers /.well-known/caldav 301 redirect preserving PROPFIND + Basic Auth
            var connected = await remote.ConnectCalDavAccountAsync(
                new()
                {
                    ServerUri = mockDav.BaseUri.AbsoluteUri,
                    Username = "alice",
                    Secret = mockDav.ExpectedPassword,
                    DisplayName = "Alice CalDAV",
                },
                Token
            );
            Assert.True(mockDav.ObservedWellKnownRedirectWithAuth);
            Assert.Equal("Alice CalDAV", connected.Connection.DisplayName);
            Assert.Equal("alice", connected.Connection.Username);
            Assert.Equal(2, connected.Calendars.Count); // tasksOnly (VTODO) excluded!

            // Never expose secret in any serialized connection response
            var listedConns = await remote.ListCalDavConnectionsAsync(new(), Token);
            Assert.Single(listedConns.CalDavConnections);
            Assert.DoesNotContain(mockDav.ExpectedPassword, listedConns.ToString(), StringComparison.Ordinal);

            var personalCal = Assert.Single(connected.Calendars, c => c.DisplayName == "Work & Life");
            var holidaysCal = Assert.Single(connected.Calendars, c => c.DisplayName == "Public Holidays");
            Assert.Equal(CalendarSourceKind.Caldav, personalCal.SourceKind);
            Assert.Equal("#3B82F6", personalCal.Color);
            Assert.True(personalCal.CanEditEvents);
            Assert.Equal(2, personalCal.EventCount);
            Assert.Equal("#10B981", holidaysCal.Color);
            Assert.False(holidaysCal.CanEditEvents);

            // Read-only CalDAV calendar blocks direct writes
            var roErr = await Assert.ThrowsAsync<CalendarApiException>(() =>
                remote.CreateCalendarEventAsync(
                    new()
                    {
                        Parent = holidaysCal.Name,
                        CalendarEvent = new()
                        {
                            Summary = "Blocked",
                            StartTime = Timestamp.FromDateTimeOffset(DateTimeOffset.UtcNow),
                        },
                    },
                    Token
                )
            );
            CalendarPluginTests.AssertErrorReason(roErr.Response, "CALENDAR_READ_ONLY");

            // 4. Incremental sync: unchanged ctag fast-path performs zero REPORT calls
            var queriesBefore = mockDav.ReportQueryCount;
            var multiGetsBefore = mockDav.ReportMultiGetCount;
            var fastSync = await remote.SyncCalDavConnectionAsync(new() { Name = connected.Connection.Name }, Token);
            Assert.Equal(queriesBefore, mockDav.ReportQueryCount);
            Assert.Equal(multiGetsBefore, mockDav.ReportMultiGetCount);
            Assert.Equal(0, fastSync.ProcessedEventCount);

            // 5. ETag diff & upstream deletion pruning
            mockDav.ObservedMultiGetHrefs.Clear();
            personal.Items.TryRemove("seed-1.ics", out _);
            personal.Items["seed-3.ics"] = new(
                """
                BEGIN:VCALENDAR
                VERSION:2.0
                PRODID:-//Mock//EN
                BEGIN:VEVENT
                UID:seed-3@dav
                DTSTART:20261203T120000Z
                DTEND:20261203T130000Z
                SUMMARY:Added Remotely
                END:VEVENT
                END:VCALENDAR
                """,
                "\"etag-seed-3\""
            );
            personal.Ctag = "ctag-v2";

            var diffSync = await remote.SyncCalDavConnectionAsync(new() { Name = connected.Connection.Name }, Token);
            Assert.True(diffSync.ProcessedEventCount >= 2);
            Assert.Contains(mockDav.ObservedMultiGetHrefs, h => h.EndsWith("/seed-3.ics", StringComparison.Ordinal));
            Assert.DoesNotContain(mockDav.ObservedMultiGetHrefs, h =>
                h.EndsWith("/seed-2.ics", StringComparison.Ordinal)
            );
            var afterDiff = (
                await remote.ListCalendarEventsAsync(new() { Parent = personalCal.Name }, Token)
            ).CalendarEvents;
            Assert.Equal(2, afterDiff.Count);
            Assert.DoesNotContain(afterDiff, e => e.IcalUid == "seed-1@dav");
            Assert.Contains(afterDiff, e => e.IcalUid == "seed-3@dav");

            // Failed sync preserves prior snapshot + records last_sync_error
            personal.Ctag = "ctag-v3-fail";
            mockDav.FailNextReport = true;
            await Assert.ThrowsAsync<CalendarApiException>(() =>
                remote.RefreshCalendarAsync(new() { Name = personalCal.Name }, Token)
            );
            var afterError = await remote.GetCalendarAsync(new() { Name = personalCal.Name }, Token);
            Assert.Equal(2, afterError.EventCount);
            Assert.NotEmpty(afterError.LastSyncError);
            mockDav.FailNextReport = false;

            // 6. Two-way write-through: PUT create, PUT update + 412 CALDAV_CONFLICT, DELETE
            var created = await remote.CreateCalendarEventAsync(
                new()
                {
                    Parent = personalCal.Name,
                    CalendarEvent = new()
                    {
                        IcalUid = "local-push-1",
                        Summary = "CalDAV Pushed Event",
                        Approximate = true,
                        Description = "Two-way sync verification",
                        Location = "Desk",
                        Uri = "https://example.com/caldav-event",
                        StartTime = Timestamp.FromDateTimeOffset(
                            new DateTimeOffset(2026, 12, 10, 15, 0, 0, TimeSpan.Zero)
                        ),
                        EndTime = Timestamp.FromDateTimeOffset(
                            new DateTimeOffset(2026, 12, 10, 16, 0, 0, TimeSpan.Zero)
                        ),
                        RecurrenceRule = "FREQ=DAILY;COUNT=2",
                        Categories = { "Sync", "CalDAV" },
                        Priority = 3,
                    },
                },
                Token
            );
            Assert.True(personal.Items.TryGetValue("local-push-1.ics", out var remoteCreated));
            Assert.Contains("RRULE:FREQ=DAILY;COUNT=2", remoteCreated.Ics, StringComparison.Ordinal);
            Assert.Contains("PRIORITY:3", remoteCreated.Ics, StringComparison.Ordinal);
            Assert.Contains("LOCATION:Desk", remoteCreated.Ics, StringComparison.Ordinal);
            Assert.Contains("CATEGORIES:Sync,CalDAV", remoteCreated.Ics, StringComparison.Ordinal);
            Assert.DoesNotContain("X-LAZYTUIHUB-", remoteCreated.Ics, StringComparison.OrdinalIgnoreCase);

            // Successful update with matching If-Match ETag
            var updated = await remote.UpdateCalendarEventAsync(
                new()
                {
                    CalendarEvent = new() { Name = created.Name, Summary = "CalDAV Updated Title" },
                    UpdateMask = new() { Paths = { "summary" } },
                },
                Token
            );
            Assert.Equal("CalDAV Updated Title", updated.Summary);
            Assert.Contains(
                "SUMMARY:CalDAV Updated Title",
                personal.Items["local-push-1.ics"].Ics,
                StringComparison.Ordinal
            );

            // Concurrent server edit changes ETag -> 412 CALDAV_CONFLICT
            personal.Items["local-push-1.ics"] = personal.Items["local-push-1.ics"] with
            {
                Etag = "\"etag-concurrent-change\"",
            };
            var conflict = await Assert.ThrowsAsync<CalendarApiException>(() =>
                remote.UpdateCalendarEventAsync(
                    new()
                    {
                        CalendarEvent = new() { Name = created.Name, Summary = "Stale Write" },
                        UpdateMask = new() { Paths = { "summary" } },
                    },
                    Token
                )
            );
            Assert.Equal((int)HttpStatusCode.Conflict, conflict.StatusCode);
            CalendarPluginTests.AssertErrorReason(conflict.Response, "CALDAV_CONFLICT");

            // Sync reconciles new ETag, then DeleteCalendarEvent removes remotely & locally
            personal.Ctag = "ctag-v4";
            await remote.RefreshCalendarAsync(new() { Name = personalCal.Name }, Token);
            Assert.True((await remote.GetCalendarEventAsync(new() { Name = created.Name }, Token)).Approximate);
            await remote.DeleteCalendarEventAsync(new() { Name = created.Name }, Token);
            Assert.False(personal.Items.ContainsKey("local-push-1.ics"));

            // 7. Disconnect with delete_calendars = false preserves snapshot as disconnected read-only
            var preserved = await remote.DisconnectCalDavConnectionAsync(
                new() { Name = connected.Connection.Name, DeleteCalendars = false },
                Token
            );
            Assert.Equal(0, preserved.DeletedCalendarCount);
            Assert.Equal(2, preserved.PreservedCalendarCount);
            Assert.Empty((await remote.ListCalDavConnectionsAsync(new(), Token)).CalDavConnections);

            var detachedCal = await remote.GetCalendarAsync(new() { Name = personalCal.Name }, Token);
            Assert.False(detachedCal.CanEditEvents);
            Assert.Equal(2, detachedCal.EventCount);
            var disconnectedRefresh = await Assert.ThrowsAsync<CalendarApiException>(() =>
                remote.RefreshCalendarAsync(new() { Name = personalCal.Name }, Token)
            );
            CalendarPluginTests.AssertErrorReason(disconnectedRefresh.Response, "CALDAV_DISCONNECTED");

            // 8. Reconnect via Bearer auth & disconnect with delete_calendars = true removes calendars
            mockDav.ExpectedBearerToken = "bearer-token-xyz";
            var bearerConn = await remote.ConnectCalDavAccountAsync(
                new()
                {
                    ServerUri = mockDav.BaseUri.AbsoluteUri,
                    AuthMode = CalDavAuthMode.Bearer,
                    Secret = "bearer-token-xyz",
                },
                Token
            );
            var wiped = await remote.DisconnectCalDavConnectionAsync(
                new() { Name = bearerConn.Connection.Name, DeleteCalendars = true },
                Token
            );
            Assert.Equal(2, wiped.DeletedCalendarCount);
            Assert.Equal(0, wiped.PreservedCalendarCount);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }
}
