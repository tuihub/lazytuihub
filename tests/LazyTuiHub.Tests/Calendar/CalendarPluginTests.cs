using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Google.Protobuf.WellKnownTypes;
using Google.Type;
using Grpc.Core;
using LazyTuiHub.Api.Access.V1;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Client;
using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Plugin.TuiHub.Calendar;
using LazyTuiHub.Plugin.TuiHub.Calendar.Api;
using LazyTuiHub.Plugin.TuiHub.Calendar.Frontend;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ProtoCalendar = LazyTuiHub.Api.Calendar.V1.Calendar;
using ProtoEvent = LazyTuiHub.Api.Calendar.V1.CalendarEvent;

namespace LazyTuiHub.Tests.Calendar;

public sealed class CalendarPluginTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LocalCrudPriorityRecurrenceAllDayTimezonesAndDeletion()
    {
        using var workspace = new PluginWorkspace();
        await using var app = ApplicationHost.Create(["--urls=http://127.0.0.1:0", $"--database={workspace.Database}"]);
        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            ICalendarApi remote = new CalendarHttpClient(http);

            var access = await remote.CheckCalendarAccessAsync(new(), Token);
            Assert.True(access.CanWrite);

            var calendar = await remote.CreateCalendarAsync(
                new()
                {
                    Calendar = new()
                    {
                        DisplayName = "Personal",
                        Color = "#2563eb",
                        TimeZone = "Asia/Shanghai",
                    },
                    RequestId = Guid.NewGuid().ToString("D"),
                },
                Token
            );
            Assert.Equal(CalendarSourceKind.Local, calendar.SourceKind);
            Assert.True(calendar.CanEditEvents);
            Assert.True(calendar.Visible);

            // Standard RFC 5545 fields & priority (0..9)
            var highPriority = await remote.CreateCalendarEventAsync(
                new()
                {
                    Parent = calendar.Name,
                    CalendarEvent = new()
                    {
                        IcalUid = "priority-1@tuihub",
                        Summary = "Launch v1.0",
                        Approximate = true,
                        Description = "Production release checklist",
                        Location = "Room A",
                        Uri = "https://example.com/launch",
                        StartTime = Timestamp.FromDateTimeOffset(
                            new DateTimeOffset(2026, 7, 10, 9, 0, 0, TimeSpan.Zero)
                        ),
                        EndTime = Timestamp.FromDateTimeOffset(
                            new DateTimeOffset(2026, 7, 10, 10, 0, 0, TimeSpan.Zero)
                        ),
                        Confirmation = EventConfirmation.Tentative,
                        Categories = { "Release", "Engineering" },
                        Priority = 1,
                    },
                },
                Token
            );
            Assert.Equal(1, highPriority.Priority);
            Assert.Equal(EventConfirmation.Tentative, highPriority.Confirmation);
            Assert.Equal("Room A", highPriority.Location);
            Assert.Equal("https://example.com/launch", highPriority.Uri);
            Assert.Equal(["Release", "Engineering"], highPriority.Categories);

            // Invalid priority outside 0..9 rejected with INVALID_PRIORITY
            var badPriority = await Assert.ThrowsAsync<CalendarApiException>(() =>
                remote.CreateCalendarEventAsync(
                    new()
                    {
                        Parent = calendar.Name,
                        CalendarEvent = new()
                        {
                            Summary = "Out of Range Priority",
                            StartTime = Timestamp.FromDateTimeOffset(
                                new DateTimeOffset(2026, 7, 11, 2, 0, 0, TimeSpan.Zero)
                            ),
                            Priority = 10,
                        },
                    },
                    Token
                )
            );
            Assert.Equal((int)HttpStatusCode.BadRequest, badPriority.StatusCode);
            AssertErrorReason(badPriority.Response, "INVALID_PRIORITY");

            // Update priority and confirmation via UpdateMask
            var updatedEvent = await remote.UpdateCalendarEventAsync(
                new()
                {
                    CalendarEvent = new()
                    {
                        Name = highPriority.Name,
                        Priority = 7,
                        Confirmation = EventConfirmation.Confirmed,
                    },
                    UpdateMask = new() { Paths = { "priority", "confirmation" } },
                },
                Token
            );
            Assert.Equal(7, updatedEvent.Priority);
            Assert.True(updatedEvent.Approximate);
            Assert.Equal(EventConfirmation.Confirmed, updatedEvent.Confirmation);

            // Invalid RRULE rejected with INVALID_RECURRENCE_RULE
            var badRule = await Assert.ThrowsAsync<CalendarApiException>(() =>
                remote.CreateCalendarEventAsync(
                    new()
                    {
                        Parent = calendar.Name,
                        CalendarEvent = new()
                        {
                            Summary = "Broken Rule",
                            StartTime = Timestamp.FromDateTimeOffset(
                                new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.Zero)
                            ),
                            RecurrenceRule = "NOT_A_VALID_RRULE",
                        },
                    },
                    Token
                )
            );
            Assert.Equal((int)HttpStatusCode.BadRequest, badRule.StatusCode);
            AssertErrorReason(badRule.Response, "INVALID_RECURRENCE_RULE");

            // Recurring weekly event with EXDATE skipping July 15
            await remote.CreateCalendarEventAsync(
                new()
                {
                    Parent = calendar.Name,
                    CalendarEvent = new()
                    {
                        IcalUid = "standup@tuihub",
                        Summary = "Weekly Standup",
                        StartTime = Timestamp.FromDateTimeOffset(
                            new DateTimeOffset(2026, 7, 8, 10, 0, 0, TimeSpan.Zero)
                        ),
                        EndTime = Timestamp.FromDateTimeOffset(
                            new DateTimeOffset(2026, 7, 8, 10, 30, 0, TimeSpan.Zero)
                        ),
                        RecurrenceRule = "FREQ=WEEKLY;COUNT=3",
                        ExceptionTimes =
                        {
                            Timestamp.FromDateTimeOffset(new DateTimeOffset(2026, 7, 15, 10, 0, 0, TimeSpan.Zero)),
                        },
                    },
                },
                Token
            );

            // Floating all-day event on 2026-07-15 (approximate is ignored for all-day events)
            var holiday = await remote.CreateCalendarEventAsync(
                new()
                {
                    Parent = calendar.Name,
                    CalendarEvent = new()
                    {
                        IcalUid = "holiday@tuihub",
                        Summary = "Summer Festival",
                        AllDay = true,
                        Approximate = true,
                        StartDate = new Date
                        {
                            Year = 2026,
                            Month = 7,
                            Day = 15,
                        },
                        EndDate = new Date
                        {
                            Year = 2026,
                            Month = 7,
                            Day = 16,
                        },
                        Priority = 3,
                    },
                },
                Token
            );
            Assert.False(holiday.Approximate);

            // Verify zero +/-1 day shift across Asia/Shanghai (+08:00) and America/New_York (-04:00)
            foreach (var tz in new[] { "Asia/Shanghai", "America/New_York" })
            {
                var occResp = await remote.QueryOccurrencesAsync(
                    new()
                    {
                        RangeStartTime = Timestamp.FromDateTimeOffset(
                            new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero)
                        ),
                        RangeEndTime = Timestamp.FromDateTimeOffset(
                            new DateTimeOffset(2026, 7, 31, 0, 0, 0, TimeSpan.Zero)
                        ),
                        ViewerTimeZone = tz,
                    },
                    Token
                );
                Assert.False(occResp.Truncated);

                var standups = occResp.Occurrences.Where(o => o.IcalUid == "standup@tuihub").ToArray();
                Assert.Equal(2, standups.Length); // July 8 & July 22; July 15 excluded by EXDATE
                Assert.Equal(
                    new DateTimeOffset(2026, 7, 8, 10, 0, 0, TimeSpan.Zero),
                    standups[0].StartTime.ToDateTimeOffset()
                );
                Assert.Equal(
                    new DateTimeOffset(2026, 7, 22, 10, 0, 0, TimeSpan.Zero),
                    standups[1].StartTime.ToDateTimeOffset()
                );

                var festival = Assert.Single(occResp.Occurrences, o => o.IcalUid == "holiday@tuihub");
                Assert.True(festival.AllDay);
                Assert.Equal(
                    new Date
                    {
                        Year = 2026,
                        Month = 7,
                        Day = 15,
                    },
                    festival.StartDate
                );
                Assert.Equal(
                    new Date
                    {
                        Year = 2026,
                        Month = 7,
                        Day = 16,
                    },
                    festival.EndDate
                );
                var expectedMidnight = CalendarSemantics.LocalDateStartToUtc(
                    new DateOnly(2026, 7, 15),
                    CalendarSemantics.ResolveTimeZoneStrict(tz)
                );
                Assert.Equal(expectedMidnight, festival.StartTime.ToDateTimeOffset());
                Assert.Equal(4, occResp.Occurrences.Count);
            }

            // Text query filter matches summary, location, description, and categories
            var queryFiltered = await remote.QueryOccurrencesAsync(
                new()
                {
                    RangeStartTime = Timestamp.FromDateTimeOffset(
                        new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero)
                    ),
                    RangeEndTime = Timestamp.FromDateTimeOffset(
                        new DateTimeOffset(2026, 7, 31, 0, 0, 0, TimeSpan.Zero)
                    ),
                    ViewerTimeZone = "UTC",
                    Query = "Room A",
                },
                Token
            );
            var launch = Assert.Single(queryFiltered.Occurrences, o => o.IcalUid == "priority-1@tuihub");
            Assert.True(launch.Approximate);
            Assert.Equal(highPriority.StartTime, launch.StartTime);
            Assert.Equal(highPriority.EndTime, launch.EndTime);

            // Converting an approximate timed event to all-day clears approximate even when unmasked
            var convertedAllDay = await remote.UpdateCalendarEventAsync(
                new()
                {
                    CalendarEvent = new()
                    {
                        Name = highPriority.Name,
                        AllDay = true,
                        StartDate = new Date
                        {
                            Year = 2026,
                            Month = 7,
                            Day = 10,
                        },
                        EndDate = new Date
                        {
                            Year = 2026,
                            Month = 7,
                            Day = 11,
                        },
                    },
                    UpdateMask = new() { Paths = { "all_day", "start_date", "end_date" } },
                },
                Token
            );
            Assert.True(convertedAllDay.AllDay);
            Assert.False(convertedAllDay.Approximate);

            // Delete without force fails on non-empty calendar; with force succeeds
            var nonEmpty = await Assert.ThrowsAsync<CalendarApiException>(() =>
                remote.DeleteCalendarAsync(new() { Name = calendar.Name, Force = false }, Token)
            );
            AssertErrorReason(nonEmpty.Response, "CALENDAR_NOT_EMPTY");

            await remote.DeleteCalendarAsync(new() { Name = calendar.Name, Force = true }, Token);
            Assert.Empty((await remote.ListCalendarsAsync(new(), Token)).Calendars);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task SubscriptionWebcalNormalizationRefreshPreservesOverridesAndHandlesFailure()
    {
        Assert.Equal(
            "https://example.com/feed.ics",
            CalendarSemantics.NormalizeSubscriptionUri("webcal://example.com/feed.ics").AbsoluteUri
        );
        Assert.Equal(
            "https://example.com/secure.ics",
            CalendarSemantics.NormalizeSubscriptionUri("webcals://example.com/secure.ics").AbsoluteUri
        );
        var badScheme = Assert.Throws<CalendarException>(() =>
            CalendarSemantics.NormalizeSubscriptionUri("ftp://example.com/feed.ics")
        );
        Assert.Equal("INVALID_SUBSCRIPTION_URI", badScheme.Reason);

        var icsPayload = """
            BEGIN:VCALENDAR
            VERSION:2.0
            PRODID:-//Test//Test//EN
            X-WR-CALNAME:Upstream Holidays
            BEGIN:VEVENT
            UID:sub-ev-1@test
            DTSTART;VALUE=DATE:20260801
            DTEND;VALUE=DATE:20260802
            SUMMARY:Old Event
            END:VEVENT
            BEGIN:VEVENT
            UID:sub-ev-2@test
            DTSTART:20260805T090000Z
            DTEND:20260805T100000Z
            SUMMARY:Team Sync
            END:VEVENT
            END:VCALENDAR
            """;
        var failUpstream = false;

        using var workspace = new PluginWorkspace();
        await using var app = ApplicationHost.Create(["--urls=http://127.0.0.1:0", $"--database={workspace.Database}"]);
        app.MapGet("/cal.ics", () =>
            failUpstream ? Results.StatusCode(500) : Results.Text(icsPayload, "text/calendar")
        );
        await app.StartAsync(Token);
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            ICalendarApi remote = new CalendarHttpClient(http);

            var sub = (
                await remote.SubscribeCalendarAsync(
                    new() { SubscriptionUri = new Uri(http.BaseAddress, "cal.ics").AbsoluteUri },
                    Token
                )
            ).Calendar;
            Assert.Equal(CalendarSourceKind.Subscription, sub.SourceKind);
            Assert.False(sub.CanEditEvents);

            var firstRefresh = await remote.RefreshCalendarAsync(new() { Name = sub.Name }, Token);
            Assert.Equal("Upstream Holidays", firstRefresh.Calendar.DisplayName);
            Assert.Equal(2, firstRefresh.UpsertedEventCount);
            Assert.Equal(2, firstRefresh.Calendar.EventCount);

            // Direct user writes blocked on subscription calendar
            var readOnlyErr = await Assert.ThrowsAsync<CalendarApiException>(() =>
                remote.CreateCalendarEventAsync(
                    new()
                    {
                        Parent = sub.Name,
                        CalendarEvent = new()
                        {
                            Summary = "Illegal",
                            StartTime = Timestamp.FromDateTimeOffset(DateTimeOffset.UtcNow),
                        },
                    },
                    Token
                )
            );
            AssertErrorReason(readOnlyErr.Response, "CALENDAR_READ_ONLY");

            // User customizes title, color, and visibility
            await remote.UpdateCalendarAsync(
                new()
                {
                    Calendar = new()
                    {
                        Name = sub.Name,
                        DisplayName = "My Custom Holidays",
                        Color = "#f59e0b",
                        Visible = false,
                    },
                    UpdateMask = new() { Paths = { "display_name", "color", "visible" } },
                },
                Token
            );

            // Second upstream snapshot renames X-WR-CALNAME, removes sub-ev-1, updates sub-ev-2, adds sub-ev-3
            icsPayload = """
                BEGIN:VCALENDAR
                VERSION:2.0
                PRODID:-//Test//Test//EN
                X-WR-CALNAME:Upstream Changed Name
                BEGIN:VEVENT
                UID:sub-ev-2@test
                DTSTART:20260805T090000Z
                DTEND:20260805T110000Z
                SUMMARY:Team Sync Updated
                END:VEVENT
                BEGIN:VEVENT
                UID:sub-ev-3@test
                DTSTART:20260806T120000Z
                DTEND:20260806T130000Z
                SUMMARY:New Upstream Event
                END:VEVENT
                END:VCALENDAR
                """;

            var secondRefresh = await remote.RefreshCalendarAsync(new() { Name = sub.Name }, Token);
            Assert.Equal("My Custom Holidays", secondRefresh.Calendar.DisplayName);
            Assert.Equal("#f59e0b", secondRefresh.Calendar.Color);
            Assert.False(secondRefresh.Calendar.Visible);
            Assert.Equal(1, secondRefresh.RemovedEventCount);
            var events = (await remote.ListCalendarEventsAsync(new() { Parent = sub.Name }, Token)).CalendarEvents;
            Assert.Equal(2, events.Count);
            Assert.DoesNotContain(events, e => e.IcalUid == "sub-ev-1@test");
            Assert.Contains(events, e => e.IcalUid == "sub-ev-2@test" && e.Summary == "Team Sync Updated");

            // Upstream failure preserves prior snapshot and persists last_sync_error
            failUpstream = true;
            await Assert.ThrowsAsync<CalendarApiException>(() =>
                remote.RefreshCalendarAsync(new() { Name = sub.Name }, Token)
            );
            var afterFailure = await remote.GetCalendarAsync(new() { Name = sub.Name }, Token);
            Assert.Equal(2, afterFailure.EventCount);
            Assert.NotEmpty(afterFailure.LastSyncError);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task IcsExportAndReimportPreservesPureStandardRfc5545Fields()
    {
        using var workspace = new PluginWorkspace();
        await using var app = ApplicationHost.Create(["--urls=http://127.0.0.1:0", $"--database={workspace.Database}"]);
        await app.StartAsync(Token);
        try
        {
            var api = app.Services.GetRequiredService<ICalendarApi>();
            var source = await api.CreateCalendarAsync(
                new()
                {
                    Calendar = new() { DisplayName = "Export Source", TimeZone = "UTC" },
                },
                Token
            );

            await api.CreateCalendarEventAsync(
                new()
                {
                    Parent = source.Name,
                    CalendarEvent = new()
                    {
                        IcalUid = "rfc5545-roundtrip@tuihub",
                        Summary = "Annual Design Review",
                        Approximate = true,
                        Description = "Architecture and roadmap review",
                        Location = "Conference Room B",
                        Uri = "https://example.com/design-review",
                        StartTime = Timestamp.FromDateTimeOffset(
                            new DateTimeOffset(2026, 9, 1, 18, 0, 0, TimeSpan.Zero)
                        ),
                        EndTime = Timestamp.FromDateTimeOffset(new DateTimeOffset(2026, 9, 1, 20, 0, 0, TimeSpan.Zero)),
                        RecurrenceRule = "FREQ=YEARLY;COUNT=2",
                        ExceptionTimes =
                        {
                            Timestamp.FromDateTimeOffset(new DateTimeOffset(2027, 9, 1, 18, 0, 0, TimeSpan.Zero)),
                        },
                        Confirmation = EventConfirmation.Tentative,
                        Categories = { "Engineering", "Planning" },
                        Priority = 1,
                    },
                },
                Token
            );

            await api.CreateCalendarEventAsync(
                new()
                {
                    Parent = source.Name,
                    CalendarEvent = new()
                    {
                        IcalUid = "rfc5545-allday@tuihub",
                        Summary = "Company Offsite",
                        AllDay = true,
                        StartDate = new Date
                        {
                            Year = 2026,
                            Month = 9,
                            Day = 10,
                        },
                        EndDate = new Date
                        {
                            Year = 2026,
                            Month = 9,
                            Day = 12,
                        },
                    },
                },
                Token
            );

            var exported = await api.ExportCalendarIcsAsync(new() { Name = source.Name }, Token);
            Assert.Contains("SUMMARY:Annual Design Review", exported.IcsContent, StringComparison.Ordinal);
            Assert.Contains(
                "DESCRIPTION:Architecture and roadmap review",
                exported.IcsContent,
                StringComparison.Ordinal
            );
            Assert.Contains("LOCATION:Conference Room B", exported.IcsContent, StringComparison.Ordinal);
            Assert.Contains("URL:https://example.com/design-review", exported.IcsContent, StringComparison.Ordinal);
            Assert.Contains("CATEGORIES:Engineering,Planning", exported.IcsContent, StringComparison.Ordinal);
            Assert.Contains("PRIORITY:1", exported.IcsContent, StringComparison.Ordinal);
            Assert.Contains("STATUS:TENTATIVE", exported.IcsContent, StringComparison.Ordinal);
            Assert.Contains("RRULE:FREQ=YEARLY;COUNT=2", exported.IcsContent, StringComparison.Ordinal);
            Assert.Contains("EXDATE:", exported.IcsContent, StringComparison.Ordinal);
            Assert.Contains("VALUE=DATE:20260910", exported.IcsContent, StringComparison.Ordinal);
            Assert.DoesNotContain("X-LAZYTUIHUB-", exported.IcsContent, StringComparison.OrdinalIgnoreCase);

            var target = await api.CreateCalendarAsync(
                new()
                {
                    Calendar = new() { DisplayName = "Import Target", TimeZone = "UTC" },
                },
                Token
            );
            var imported = await api.ImportCalendarIcsAsync(
                new() { Name = target.Name, IcsContent = exported.IcsContent },
                Token
            );
            Assert.Equal(2, imported.ImportedEventCount);

            var restoredEvents = (
                await api.ListCalendarEventsAsync(new() { Parent = target.Name }, Token)
            ).CalendarEvents;
            var restored = Assert.Single(restoredEvents, e => e.IcalUid == "rfc5545-roundtrip@tuihub");
            Assert.Equal("Annual Design Review", restored.Summary);
            Assert.Equal("Architecture and roadmap review", restored.Description);
            Assert.Equal("Conference Room B", restored.Location);
            Assert.Equal("https://example.com/design-review", restored.Uri);
            Assert.Equal("FREQ=YEARLY;COUNT=2", restored.RecurrenceRule);
            Assert.Single(restored.ExceptionTimes);
            Assert.Equal(EventConfirmation.Tentative, restored.Confirmation);
            Assert.Equal(["Engineering", "Planning"], restored.Categories);
            Assert.Equal(1, restored.Priority);
            Assert.False(restored.Approximate);

            // Re-importing standard .ics onto an approximate timed event preserves the local approximate flag
            var markedApproximate = await api.UpdateCalendarEventAsync(
                new()
                {
                    CalendarEvent = new() { Name = restored.Name, Approximate = true },
                    UpdateMask = new() { Paths = { "approximate" } },
                },
                Token
            );
            Assert.True(markedApproximate.Approximate);
            var reimportedIcs = exported.IcsContent.Replace(
                "SUMMARY:Annual Design Review",
                "SUMMARY:Annual Design Review v2",
                StringComparison.Ordinal
            );
            var reimported = await api.ImportCalendarIcsAsync(
                new() { Name = target.Name, IcsContent = reimportedIcs },
                Token
            );
            Assert.Equal(2, reimported.UpdatedEventCount);
            var refreshed = await api.GetCalendarEventAsync(new() { Name = restored.Name }, Token);
            Assert.Equal("Annual Design Review v2", refreshed.Summary);
            Assert.True(refreshed.Approximate);

            var restoredAllDay = Assert.Single(restoredEvents, e => e.IcalUid == "rfc5545-allday@tuihub");
            Assert.True(restoredAllDay.AllDay);
            Assert.Equal(
                new Date
                {
                    Year = 2026,
                    Month = 9,
                    Day = 10,
                },
                restoredAllDay.StartDate
            );
            Assert.Equal(
                new Date
                {
                    Year = 2026,
                    Month = 9,
                    Day = 12,
                },
                restoredAllDay.EndDate
            );

            // Invalid ICS and oversized ICS checks
            var invalid = await Assert.ThrowsAsync<RpcException>(() =>
                api.ImportCalendarIcsAsync(new() { Name = target.Name, IcsContent = "not valid ics" }, Token)
            );
            Assert.Equal(StatusCode.InvalidArgument, invalid.StatusCode);

            var oversized = new string('A', IcsCodec.MaxPayloadBytes + 16);
            var tooLarge = Assert.Throws<CalendarException>(() => IcsCodec.Parse(oversized));
            Assert.Equal("ICS_PAYLOAD_TOO_LARGE", tooLarge.Reason);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task CrossPluginLedgerAllThreeChannelsReadOnlyAndRestartRetention()
    {
        using var workspace = new PluginWorkspace();
        string pluginCalendarName;

        await using (
            var app = ApplicationHost.Create(["--urls=http://127.0.0.1:0", $"--database={workspace.Database}"])
        )
        {
            await app.StartAsync(Token);
            try
            {
                using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
                ICalendarApi remote = new CalendarHttpClient(http);
                var ledger = app.Services.GetRequiredService<ICalendarLedger>();
                var workflows = app.Services.GetRequiredService<WorkflowRuntime>();

                // Channel 1: C# DI ICalendarLedger
                var spec = new PluginCalendarSpec(
                    OwnerPluginId: "lazytuihub.plugin.example.tracker",
                    ExternalCalendarKey: "sessions",
                    DisplayName: "Activity Sessions",
                    LocalizedTitles: new Dictionary<string, string> { ["zh-CN"] = "活动记录" },
                    Color: "#7c3aed"
                );
                var calId = ledger.EnsurePluginCalendar(spec);
                pluginCalendarName = $"calendars/{calId}";

                var batch1 = new PluginCalendarUpsertBatch(
                    spec,
                    [
                        new PluginCalendarEventDraft(
                            Uid: "session-1",
                            Summary: "Session One",
                            StartTime: new DateTimeOffset(2026, 10, 1, 10, 0, 0, TimeSpan.Zero),
                            EndTime: new DateTimeOffset(2026, 10, 1, 11, 0, 0, TimeSpan.Zero),
                            Description: "Tracked activity entry",
                            Categories: ["Activity"],
                            Priority: 5
                        ),
                    ]
                );
                Assert.Equal(1, ledger.UpsertPluginEvents(batch1).UpsertedCount);
                // Idempotent re-upsert updates without duplicating
                Assert.Equal(1, ledger.UpsertPluginEvents(batch1).UpsertedCount);
                Assert.Single(
                    (await remote.ListCalendarEventsAsync(new() { Parent = pluginCalendarName }, Token)).CalendarEvents
                );

                // User cannot edit/delete plugin events, but CAN rename/recolor/hide the plugin calendar
                var ev = (
                    await remote.ListCalendarEventsAsync(new() { Parent = pluginCalendarName }, Token)
                ).CalendarEvents.Single();
                Assert.True(ev.ReadOnly);
                var editBlocked = await Assert.ThrowsAsync<CalendarApiException>(() =>
                    remote.DeleteCalendarEventAsync(new() { Name = ev.Name }, Token)
                );
                AssertErrorReason(editBlocked.Response, "CALENDAR_READ_ONLY");

                await remote.UpdateCalendarAsync(
                    new()
                    {
                        Calendar = new()
                        {
                            Name = pluginCalendarName,
                            DisplayName = "My Tracker",
                            Color = "#ec4899",
                            Visible = true,
                        },
                        UpdateMask = new() { Paths = { "display_name", "color", "visible" } },
                    },
                    Token
                );

                // Channel 2: Workflow node calendar.upsert-events
                StreamNodes.Source<PluginCalendarUpsertBatch>(
                    workflows.Registry.Registration,
                    "test.calendar-batch-source",
                    "test",
                    (context, _) =>
                        new[]
                        {
                            new DataPacket<PluginCalendarUpsertBatch>((PluginCalendarUpsertBatch)context.Run.Input!),
                        }.ToAsyncEnumerable()
                );
                StreamNodes.RegisterOutput<CalendarSyncResult>(
                    workflows.Registry.Registration,
                    "test.calendar-sync-out",
                    "test"
                );
                workflows.Save(
                    StreamWorkflow.Chain(
                        "test.calendar-ledger-flow",
                        [
                            PipelineNode.Create("src", "test.calendar-batch-source"),
                            PipelineNode.Create("upsert", "calendar.upsert-events"),
                            PipelineNode.Create("out", "test.calendar-sync-out"),
                        ]
                    )
                );
                var executor = app.Services.GetRequiredService<IWorkflowExecutor>();
                var flowResults = await executor.CollectAsync<CalendarSyncResult>(
                    "test.calendar-ledger-flow",
                    new PluginCalendarUpsertBatch(
                        spec,
                        [
                            new PluginCalendarEventDraft(
                                Uid: "session-2",
                                Summary: "Workflow Session Two",
                                StartTime: new DateTimeOffset(2026, 10, 2, 14, 0, 0, TimeSpan.Zero),
                                EndTime: new DateTimeOffset(2026, 10, 2, 15, 0, 0, TimeSpan.Zero),
                                Priority: 3
                            ),
                        ]
                    ),
                    Token
                );
                Assert.Equal(calId, Assert.Single(flowResults).CalendarId);

                // Channel 3: HTTP SyncPluginCalendar & RemovePluginEvents
                var httpSync = await remote.SyncPluginCalendarAsync(
                    new()
                    {
                        OwnerPluginId = spec.OwnerPluginId,
                        ExternalCalendarKey = spec.ExternalCalendarKey,
                        DisplayName = "Upstream Renamed Again",
                        Events =
                        {
                            new ProtoEvent
                            {
                                IcalUid = "session-3",
                                Summary = "HTTP Session Three",
                                StartTime = Timestamp.FromDateTimeOffset(
                                    new DateTimeOffset(2026, 10, 3, 9, 0, 0, TimeSpan.Zero)
                                ),
                                EndTime = Timestamp.FromDateTimeOffset(
                                    new DateTimeOffset(2026, 10, 3, 10, 0, 0, TimeSpan.Zero)
                                ),
                                Priority = 1,
                            },
                        },
                    },
                    Token
                );
                Assert.Equal("My Tracker", httpSync.Calendar.DisplayName); // User rename preserved!
                Assert.Equal("#ec4899", httpSync.Calendar.Color);
                Assert.Equal(3, httpSync.Calendar.EventCount);

                var removed = await remote.RemovePluginEventsAsync(
                    new()
                    {
                        OwnerPluginId = spec.OwnerPluginId,
                        ExternalCalendarKey = spec.ExternalCalendarKey,
                        IcalUids = { "session-1" },
                    },
                    Token
                );
                Assert.Equal(1, removed.RemovedEventCount);
            }
            finally
            {
                await app.StopAsync(CancellationToken.None);
            }
        }

        // Verify lossless persistence across host restart
        await using var restarted = ApplicationHost.Create([
            "--urls=http://127.0.0.1:0",
            $"--database={workspace.Database}",
        ]);
        var localApi = restarted.Services.GetRequiredService<ICalendarApi>();
        var persistedCal = await localApi.GetCalendarAsync(new() { Name = pluginCalendarName }, Token);
        Assert.Equal("My Tracker", persistedCal.DisplayName);
        Assert.Equal(2, persistedCal.EventCount);
    }

    [Fact]
    public async Task MultiAccountUriAclIsolatesCalendarsAndBroadcastsNonSensitiveSseHints()
    {
        using var workspace = new PluginWorkspace();
        using var certificate = TestTls.CreateLocalCertificate();
        var certFile = Path.Combine(workspace.DirectoryPath, "loopback.pfx");
        var password = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(certFile, certificate.Export(X509ContentType.Pkcs12, password), Token);

        await using var app = ApplicationHost.Create([
            "--Access:Enabled=true",
            "--Access:AdminUser=admin",
            $"--Access:AdminPassword={password}",
            $"--database={workspace.Database}",
            "--Kestrel:Endpoints:Main:Url=https://127.0.0.1:0",
            $"--Kestrel:Endpoints:Main:Certificate:Path={certFile}",
            $"--Kestrel:Endpoints:Main:Certificate:Password={password}",
        ]);
        await app.StartAsync(Token);
        try
        {
            var endpoint = new Uri(app.Urls.Single());
            using var adminHttp = TestTls.CreateClient(endpoint, certificate);
            using var readerHttp = TestTls.CreateClient(endpoint, certificate);

            var adminSession = await AuthenticateAsync(adminHttp, "admin", password);
            adminHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminSession.Token);

            await CreateUserAsync(workspace, adminSession.Token, "reader", password);
            var readerSession = await AuthenticateAsync(readerHttp, "reader", password);
            readerHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                readerSession.Token
            );

            ICalendarApi adminApi = new CalendarHttpClient(adminHttp);
            ICalendarApi readerApi = new CalendarHttpClient(readerHttp);

            // Subscribe to SSE before mutating
            using var sseCts = CancellationTokenSource.CreateLinkedTokenSource(Token);
            sseCts.CancelAfter(TimeSpan.FromSeconds(10));
            using var sseResp = await adminHttp.GetAsync(
                "/api/v1/events",
                HttpCompletionOption.ResponseHeadersRead,
                sseCts.Token
            );
            Assert.Equal(HttpStatusCode.OK, sseResp.StatusCode);
            await using var sseStream = await sseResp.Content.ReadAsStreamAsync(sseCts.Token);
            using var sseReader = new StreamReader(sseStream);
            _ = await sseReader.ReadLineAsync(sseCts.Token); // : connected

            var secretTitle = "TopSecretPersonalAgenda";
            var adminCal = await adminApi.CreateCalendarAsync(
                new() { Calendar = new() { DisplayName = secretTitle } },
                Token
            );
            await adminApi.CreateCalendarEventAsync(
                new()
                {
                    Parent = adminCal.Name,
                    CalendarEvent = new()
                    {
                        Summary = "Private Medical Appointment",
                        StartTime = Timestamp.FromDateTimeOffset(
                            new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero)
                        ),
                        EndTime = Timestamp.FromDateTimeOffset(
                            new DateTimeOffset(2026, 11, 1, 10, 0, 0, TimeSpan.Zero)
                        ),
                    },
                },
                Token
            );

            // Verify SSE carries only non-sensitive invalidation hint
            string? dataLine = null;
            while (!sseCts.IsCancellationRequested)
            {
                var line = await sseReader.ReadLineAsync(sseCts.Token);
                if (line is null)
                    break;
                if (line.StartsWith("data: ", StringComparison.Ordinal))
                {
                    dataLine = line["data: ".Length..];
                    if (dataLine.Contains("calendar.changed", StringComparison.Ordinal))
                        break;
                }
            }
            Assert.NotNull(dataLine);
            Assert.Contains("lazytuihub.plugin.tuihub.calendar", dataLine, StringComparison.Ordinal);
            Assert.DoesNotContain(secretTitle, dataLine, StringComparison.Ordinal);
            Assert.DoesNotContain("Private Medical Appointment", dataLine, StringComparison.Ordinal);

            // Reader cannot see Admin's calendar or occurrences
            Assert.Empty((await readerApi.ListCalendarsAsync(new(), Token)).Calendars);
            var readerOccs = await readerApi.QueryOccurrencesAsync(
                new()
                {
                    RangeStartTime = Timestamp.FromDateTimeOffset(
                        new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero)
                    ),
                    RangeEndTime = Timestamp.FromDateTimeOffset(
                        new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.Zero)
                    ),
                },
                Token
            );
            Assert.Empty(readerOccs.Occurrences);

            var forbidden = await Assert.ThrowsAsync<CalendarApiException>(() =>
                readerApi.GetCalendarAsync(new() { Name = adminCal.Name }, Token)
            );
            Assert.Equal((int)HttpStatusCode.NotFound, forbidden.StatusCode);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    private static async Task<AuthenticateUserResponse> AuthenticateAsync(
        HttpClient http,
        string username,
        string password
    )
    {
        var sessions = new SessionHttpClient(http);
        return await sessions.AuthenticateUserAsync(
            new AuthenticateUserRequest { Username = username, Password = password },
            Token
        );
    }

    private static Task<string> CreateUserAsync(
        PluginWorkspace workspace,
        string adminToken,
        string username,
        string password
    ) =>
        workspace.SuccessAsync(
            "access",
            "create-user",
            "--Access:Enabled=true",
            $"--Access:Session={adminToken}",
            $"--username={username}",
            $"--Access:Password={password}"
        );

    internal static void AssertErrorReason(string? jsonBody, string expectedReason)
    {
        using var doc = JsonDocument.Parse(Assert.IsType<string>(jsonBody));
        Assert.Contains(doc.RootElement.GetProperty("details").EnumerateArray(), item =>
            item.TryGetProperty("reason", out var reason) && reason.GetString() == expectedReason
        );
    }
}
