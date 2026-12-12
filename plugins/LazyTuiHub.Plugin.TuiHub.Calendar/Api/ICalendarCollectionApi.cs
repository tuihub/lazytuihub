using Google.Protobuf.WellKnownTypes;
using LazyTuiHub.Api.Calendar.V1;
using ProtoCalendar = LazyTuiHub.Api.Calendar.V1.Calendar;

namespace LazyTuiHub.Plugin.TuiHub.Calendar.Api;

public interface ICalendarCollectionApi
{
    Task<CheckCalendarAccessResponse> CheckCalendarAccessAsync(
        CheckCalendarAccessRequest request,
        CancellationToken cancellationToken = default
    );
    Task<ProtoCalendar> CreateCalendarAsync(
        CreateCalendarRequest request,
        CancellationToken cancellationToken = default
    );
    Task<SubscribeCalendarResponse> SubscribeCalendarAsync(
        SubscribeCalendarRequest request,
        CancellationToken cancellationToken = default
    );
    Task<ListCalendarsResponse> ListCalendarsAsync(
        ListCalendarsRequest request,
        CancellationToken cancellationToken = default
    );
    Task<ProtoCalendar> GetCalendarAsync(GetCalendarRequest request, CancellationToken cancellationToken = default);
    Task<ProtoCalendar> UpdateCalendarAsync(
        UpdateCalendarRequest request,
        CancellationToken cancellationToken = default
    );
    Task<Empty> DeleteCalendarAsync(DeleteCalendarRequest request, CancellationToken cancellationToken = default);
    Task<RefreshCalendarResponse> RefreshCalendarAsync(
        RefreshCalendarRequest request,
        CancellationToken cancellationToken = default
    );
    Task<ImportCalendarIcsResponse> ImportCalendarIcsAsync(
        ImportCalendarIcsRequest request,
        CancellationToken cancellationToken = default
    );
    Task<ExportCalendarIcsResponse> ExportCalendarIcsAsync(
        ExportCalendarIcsRequest request,
        CancellationToken cancellationToken = default
    );
}
