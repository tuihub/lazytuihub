using LazyTuiHub.Plugin.TuiHub.Calendar.Api;
using LazyTuiHub.Plugin.TuiHub.Calendar.Frontend;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed class CalendarClient : IPluginFrontend
{
    public void Configure(PluginServices registration)
    {
        registration.Services.AddTransient<ICalendarApi, CalendarHttpClient>();
        registration.AddCapabilities<CalendarOperations>("calendar");
    }
}
