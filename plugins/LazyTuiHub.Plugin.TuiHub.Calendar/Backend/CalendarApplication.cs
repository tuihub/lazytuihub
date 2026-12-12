using Google.Protobuf.WellKnownTypes;
using LazyTuiHub.Api;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Api.Hosting;
using LazyTuiHub.Plugin.TuiHub.Calendar.Api;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using ProtoCalendar = LazyTuiHub.Api.Calendar.V1.Calendar;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed partial class CalendarApplication(
    CalendarStore store,
    CalDavSyncService calDavSync,
    CalendarOperationsRunner runner,
    IDataProtectionProvider protection,
    ILogger<CalendarApplication> logger,
    IWebEventBroadcaster? broadcaster = null
) : ICalendarApi
{
    private const string CalDavScope = "caldav";
    private const int SnakeCaseBufferPadding = 4;
    private readonly PageTokens tokens = new(protection);

    public Task<CheckCalendarAccessResponse> CheckCalendarAccessAsync(
        CheckCalendarAccessRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new CheckCalendarAccessResponse { CanWrite = store.CanWriteCalendars() });
        });

    public Task<ProtoCalendar> CreateCalendarAsync(
        CreateCalendarRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var input = request.Calendar
                ?? throw CalendarException.InvalidArgument("MISSING_CALENDAR", "Provide a calendar definition.");
            var created = store.CreateLocalCalendar(
                request.CalendarId,
                input.DisplayName,
                input.Description,
                input.Color,
                input.TimeZone,
                visible: true,
                request.RequestId
            );
            NotifyChanged("calendar");
            return Task.FromResult(CalendarProtoMapper.ToProto(created, store));
        });

    public Task<SubscribeCalendarResponse> SubscribeCalendarAsync(
        SubscribeCalendarRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var normalizedUri = CalendarSemantics.NormalizeSubscriptionUri(request.SubscriptionUri);
            var created = store.SubscribeCalendar(
                normalizedUri,
                request.DisplayName,
                request.Color,
                request.TimeZone,
                request.CalendarId,
                request.RequestId
            );
            NotifyChanged("subscription");
            return Task.FromResult(
                new SubscribeCalendarResponse { Calendar = CalendarProtoMapper.ToProto(created, store) }
            );
        });

    public Task<ListCalendarsResponse> ListCalendarsAsync(
        ListCalendarsRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var size = PageTokens.PageSize(request.PageSize);
            var scope = store.CalendarCollectionUri;
            var after = tokens.Decode(scope, request.PageToken, string.Empty);
            var rows = store.ListCalendars(new(AfterId: after, Count: (long)size + 1));
            var response = new ListCalendarsResponse();
            response.Calendars.AddRange(rows.Take(size).Select(c => CalendarProtoMapper.ToProto(c, store)));
            if (rows.Count > size)
                response.NextPageToken = tokens.Encode(scope, rows[size - 1].Id);
            return Task.FromResult(response);
        });

    public Task<ProtoCalendar> GetCalendarAsync(
        GetCalendarRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = CalendarServicePaths.CalendarId(request.Name);
            return Task.FromResult(CalendarProtoMapper.ToProto(store.GetCalendar(id), store));
        });

    public Task<ProtoCalendar> UpdateCalendarAsync(
        UpdateCalendarRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var input = request.Calendar
                ?? throw CalendarException.InvalidArgument("MISSING_CALENDAR", "Provide a calendar.");
            var id = CalendarServicePaths.CalendarId(input.Name);
            var paths = NormalizeMask(request.UpdateMask);
            var updateAll = paths.Count == 0 || paths.Contains("*");
            if (!updateAll)
                ValidateCalendarUpdateMask(paths);

            var updated = store.UpdateCalendar(
                id,
                displayName: ShouldUpdate(updateAll, paths, "display_name") ? input.DisplayName : null,
                description: ShouldUpdate(updateAll, paths, "description") ? input.Description : null,
                color: ShouldUpdate(updateAll, paths, "color") ? input.Color : null,
                timeZone: ShouldUpdate(updateAll, paths, "time_zone") ? input.TimeZone : null,
                visible: ShouldUpdate(updateAll, paths, "visible") ? input.Visible : null
            );
            NotifyChanged("calendar");
            return Task.FromResult(CalendarProtoMapper.ToProto(updated, store));
        });

    public Task<Empty> DeleteCalendarAsync(
        DeleteCalendarRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = CalendarServicePaths.CalendarId(request.Name);
            store.DeleteCalendar(id, request.Force);
            NotifyChanged("calendar");
            return Task.FromResult(new Empty());
        });

    public Task<RefreshCalendarResponse> RefreshCalendarAsync(
        RefreshCalendarRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(async () =>
        {
            var id = CalendarServicePaths.CalendarId(request.Name);
            var calendar = store.GetCalendar(id);
            if (!store.CanManageCalendar(id))
                throw new LazyTuiHub.Framework.AccessDeniedException();

            if (calendar.SourceKind == CalendarSourceKind.Subscription)
            {
                try
                {
                    var outcome = await runner.RefreshSubscriptionAsync(id, cancellationToken);
                    var refreshed = store.GetCalendar(id);
                    return new RefreshCalendarResponse
                    {
                        Calendar = CalendarProtoMapper.ToProto(refreshed, store),
                        UpsertedEventCount = outcome?.UpsertedCount ?? 0,
                        RemovedEventCount = outcome?.RemovedCount ?? 0,
                    };
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    var message = error.InnerException?.Message ?? error.Message;
                    store.RecordCalendarSyncError(id, message);
                    throw;
                }
            }

            if (calendar.SourceKind == CalendarSourceKind.Caldav)
            {
                var (refreshed, upserted, removed) = await calDavSync.RefreshCalendarAsync(
                    calendar,
                    force: false,
                    cancellationToken
                );
                NotifyChanged(CalDavScope);
                return new RefreshCalendarResponse
                {
                    Calendar = CalendarProtoMapper.ToProto(refreshed, store),
                    UpsertedEventCount = upserted,
                    RemovedEventCount = removed,
                };
            }

            throw CalendarException.FailedPrecondition(
                "CALENDAR_NOT_REFRESHABLE",
                "Only remote subscription and active CalDAV calendars can be refreshed."
            );
        });

    public Task<ImportCalendarIcsResponse> ImportCalendarIcsAsync(
        ImportCalendarIcsRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = CalendarServicePaths.CalendarId(request.Name);
            var calendar = store.GetCalendar(id);
            var parsed = IcsCodec.Parse(request.IcsContent, calendar.TimeZone);
            var (updated, imported, updatedCount, removed) = store.ImportIcsIntoLocalCalendar(
                id,
                parsed,
                request.ReplaceExisting
            );
            NotifyChanged("import");
            return Task.FromResult(
                new ImportCalendarIcsResponse
                {
                    Calendar = CalendarProtoMapper.ToProto(updated, store),
                    ImportedEventCount = imported,
                    UpdatedEventCount = updatedCount,
                    RemovedEventCount = removed,
                }
            );
        });

    public Task<ExportCalendarIcsResponse> ExportCalendarIcsAsync(
        ExportCalendarIcsRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = CalendarServicePaths.CalendarId(request.Name);
            var calendar = store.GetCalendar(id);
            var events = store.ListEvents(id);
            var ics = IcsCodec.SerializeCalendar(calendar, events);
            return Task.FromResult(
                new ExportCalendarIcsResponse
                {
                    IcsContent = ics,
                    SuggestedFilename = CalendarSemantics.SanitizeFilename(calendar.ResolvedTitle),
                }
            );
        });

    public Task<ConnectCalDavAccountResponse> ConnectCalDavAccountAsync(
        ConnectCalDavAccountRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(async () =>
        {
            var (connection, calendars) = await calDavSync.ConnectAsync(request, cancellationToken);
            NotifyChanged(CalDavScope);
            var response = new ConnectCalDavAccountResponse
            {
                Connection = CalendarProtoMapper.ToProto(connection, store),
            };
            response.Calendars.AddRange(calendars.Select(c => CalendarProtoMapper.ToProto(c, store)));
            return response;
        });

    public Task<ListCalDavConnectionsResponse> ListCalDavConnectionsAsync(
        ListCalDavConnectionsRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var size = PageTokens.PageSize(request.PageSize);
            var scope = store.ConnectionsCollectionUri;
            var after = tokens.Decode(scope, request.PageToken, string.Empty);
            var rows = store.ListCalDavConnections(after, (long)size + 1);
            var response = new ListCalDavConnectionsResponse();
            response.CalDavConnections.AddRange(rows.Take(size).Select(c => CalendarProtoMapper.ToProto(c, store)));
            if (rows.Count > size)
                response.NextPageToken = tokens.Encode(scope, rows[size - 1].Id);
            return Task.FromResult(response);
        });

    public Task<CalDavConnection> GetCalDavConnectionAsync(
        GetCalDavConnectionRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = CalendarServicePaths.CalDavConnectionId(request.Name);
            return Task.FromResult(CalendarProtoMapper.ToProto(store.GetCalDavConnection(id), store));
        });

    public Task<SyncCalDavConnectionResponse> SyncCalDavConnectionAsync(
        SyncCalDavConnectionRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(async () =>
        {
            var id = CalendarServicePaths.CalDavConnectionId(request.Name);
            var (connection, syncedCalendars, processedEvents) = await calDavSync.SyncConnectionAsync(
                id,
                request.Force,
                cancellationToken
            );
            NotifyChanged(CalDavScope);
            return new SyncCalDavConnectionResponse
            {
                Connection = CalendarProtoMapper.ToProto(connection, store),
                SyncedCalendarCount = syncedCalendars,
                ProcessedEventCount = processedEvents,
            };
        });

    public Task<DisconnectCalDavConnectionResponse> DisconnectCalDavConnectionAsync(
        DisconnectCalDavConnectionRequest request,
        CancellationToken cancellationToken = default
    ) =>
        RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = CalendarServicePaths.CalDavConnectionId(request.Name);
            var (deleted, preserved) = store.DisconnectCalDavConnection(id, request.DeleteCalendars);
            NotifyChanged(CalDavScope);
            return Task.FromResult(
                new DisconnectCalDavConnectionResponse
                {
                    DeletedCalendarCount = deleted,
                    PreservedCalendarCount = preserved,
                }
            );
        });

    private void NotifyChanged(string scope) =>
        broadcaster?.Publish(PluginProject.Id, "calendar.changed", new { scope });

    private static bool ShouldUpdate(bool updateAll, HashSet<string> paths, string field) =>
        updateAll || paths.Contains(field);

    private static void ValidateCalendarUpdateMask(HashSet<string> paths)
    {
        var invalid = paths.FirstOrDefault(path =>
            path is not ("display_name" or "description" or "color" or "time_zone" or "visible")
        );
        if (invalid is not null)
            throw CalendarException.InvalidArgument(
                "INVALID_UPDATE_MASK",
                $"Field '{invalid}' is not mutable on Calendar."
            );
    }

    private static HashSet<string> NormalizeMask(FieldMask? mask)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (mask is null)
            return set;
        foreach (var trimmed in mask.Paths.Select(raw => raw.Trim()).Where(value => value.Length > 0))
            set.Add(ToSnakeCase(trimmed));
        return set;
    }

    private static string ToSnakeCase(string value)
    {
        if (string.Equals(value, "*", StringComparison.Ordinal) || value.Contains('_'))
            return value;
        var chars = new List<char>(value.Length + SnakeCaseBufferPadding);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsUpper(c))
            {
                if (i > 0)
                    chars.Add('_');
                chars.Add(char.ToLowerInvariant(c));
            }
            else
            {
                chars.Add(c);
            }
        }
        return new string(chars.ToArray());
    }

    private Task<T> RunAsync<T>(Func<Task<T>> run) =>
        ApiErrors.RunAsync(run, logger, error =>
            error is CalendarException cal ? RpcErrors.Create(cal.StatusCode, cal.Reason, cal.Message) : null
        );
}
