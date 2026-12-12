using Google.Protobuf.WellKnownTypes;
using LazyTuiHub.Api.Calendar.V1;

namespace LazyTuiHub.Plugin.TuiHub.Calendar.Api;

public interface ICalendarEventApi
{
    Task<CalendarEvent> CreateCalendarEventAsync(
        CreateCalendarEventRequest request,
        CancellationToken cancellationToken = default
    );
    Task<ListCalendarEventsResponse> ListCalendarEventsAsync(
        ListCalendarEventsRequest request,
        CancellationToken cancellationToken = default
    );
    Task<CalendarEvent> GetCalendarEventAsync(
        GetCalendarEventRequest request,
        CancellationToken cancellationToken = default
    );
    Task<CalendarEvent> UpdateCalendarEventAsync(
        UpdateCalendarEventRequest request,
        CancellationToken cancellationToken = default
    );
    Task<Empty> DeleteCalendarEventAsync(
        DeleteCalendarEventRequest request,
        CancellationToken cancellationToken = default
    );
    Task<QueryOccurrencesResponse> QueryOccurrencesAsync(
        QueryOccurrencesRequest request,
        CancellationToken cancellationToken = default
    );
    Task<SummarizeChronicleResponse> SummarizeChronicleAsync(
        SummarizeChronicleRequest request,
        CancellationToken cancellationToken = default
    );
}
