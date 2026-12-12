using LazyTuiHub.Api.Calendar.V1;

namespace LazyTuiHub.Plugin.TuiHub.Calendar.Api;

public interface ICalDavApi
{
    Task<SyncPluginCalendarResponse> SyncPluginCalendarAsync(
        SyncPluginCalendarRequest request,
        CancellationToken cancellationToken = default
    );
    Task<RemovePluginEventsResponse> RemovePluginEventsAsync(
        RemovePluginEventsRequest request,
        CancellationToken cancellationToken = default
    );
    Task<ConnectCalDavAccountResponse> ConnectCalDavAccountAsync(
        ConnectCalDavAccountRequest request,
        CancellationToken cancellationToken = default
    );
    Task<ListCalDavConnectionsResponse> ListCalDavConnectionsAsync(
        ListCalDavConnectionsRequest request,
        CancellationToken cancellationToken = default
    );
    Task<CalDavConnection> GetCalDavConnectionAsync(
        GetCalDavConnectionRequest request,
        CancellationToken cancellationToken = default
    );
    Task<SyncCalDavConnectionResponse> SyncCalDavConnectionAsync(
        SyncCalDavConnectionRequest request,
        CancellationToken cancellationToken = default
    );
    Task<DisconnectCalDavConnectionResponse> DisconnectCalDavConnectionAsync(
        DisconnectCalDavConnectionRequest request,
        CancellationToken cancellationToken = default
    );
}
