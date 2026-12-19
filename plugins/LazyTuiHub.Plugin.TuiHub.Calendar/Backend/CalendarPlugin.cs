using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Calendar.Api;
using LazyTuiHub.Plugin.TuiHub.Calendar.Frontend;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed class CalendarPlugin : IApplicationPlugin
{
    private const string CalendarPageId = "calendar";
    private static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(30);

    public void Configure(PluginRegistration registration)
    {
        var interval =
            registration.Settings.ValueKind == JsonValueKind.Object
            && registration.Settings.TryGetProperty("refreshInterval", out var setting)
            && setting.ValueKind == JsonValueKind.String
                ? TimeSpan.Parse(setting.GetString()!, CultureInfo.InvariantCulture)
                : registration.Configuration.GetValue<TimeSpan?>("calendar-refresh-interval") ?? DefaultInterval;
        if (interval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(registration), "Calendar refresh interval must be positive.");

        var worker = registration.Configuration.GetValue<bool>("worker");
        foreach (var step in CalendarSchema.Migrations(registration.Storage.Db))
            registration.Migrations.Add(step);

        registration.Services.AddKeyedSingleton<HttpMessageHandler>(PluginProject.Id, (_, _) => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                CheckCertificateRevocationList = worker,
                UseProxy = !worker,
            });

        registration.Services.AddSingleton(_ => new CalendarStore(registration.Storage.Db));
        registration.Services.AddSingleton<CalDavClient>();
        registration.Services.AddSingleton<CalDavSyncService>();
        registration.Services.AddSingleton(services => new CalendarOperationsRunner(
            services.GetRequiredService<IWorkflowExecutor>(),
            interval
        ));
        registration.Services.AddSingleton<ICalendarLedger>(services => new CalendarLedger(
            services.GetRequiredService<CalendarStore>(),
            services.GetService<IWebEventBroadcaster>()
        ));
        registration.Services.AddSingleton<ICalendarApi>(services => new CalendarApplication(
            services.GetRequiredService<CalendarStore>(),
            services.GetRequiredService<CalDavSyncService>(),
            services.GetRequiredService<CalendarOperationsRunner>(),
            services.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(),
            services.GetRequiredService<Microsoft.Extensions.Logging.ILogger<CalendarApplication>>(),
            services.GetService<IWebEventBroadcaster>()
        ));
        registration.Services.AddSingleton<CalendarRefreshWorker>();

        registration.DataTypes.Add("calendar.calendar");
        registration.DataTypes.Add("calendar.event");

        registration.RegisterNodes = (nodes, services) =>
            CalendarModule.Register(
                nodes,
                services.GetRequiredService<CalendarStore>(),
                services.GetRequiredService<ICalendarLedger>(),
                services.GetService<IWebEventBroadcaster>()
            );

        foreach (var workflow in CalendarModule.Pipelines(interval))
            registration.Workflows.Add(workflow);

        registration.Tasks.Add(
            new("calendar.refresh", ["calendar.sync-subscriptions"], (services, token) =>
                services.GetRequiredService<CalendarRefreshWorker>().RunAsync(token)
            )
        );

        registration.Pages.Add(
            new(
                CalendarPageId,
                "Calendar",
                CalendarPageId,
                new(PluginProject.Id, CalendarStore.CalendarsResource, AccessMode.Read),
                Order: 30,
                LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "日历" }
            )
        );
        var calendarKey = ResourceUri.PluginKey(PluginProject.Id);
        registration.ResourceLinks.Add(
            new(
                calendarKey,
                "calendars/{calendar}/events/{event}",
                CalendarPageId,
                "?event=calendars/{calendar}/events/{event}&date={?date}"
            )
        );
        registration.ResourceLinks.Add(
            new(calendarKey, "calendars/{calendar}", CalendarPageId, "?calendar=calendars/{calendar}")
        );
        registration.ResourceLinks.Add(new(calendarKey, "calendars", CalendarPageId, ""));

        registration.AddCapabilities<CalendarOperations>(CalendarPageId);
        registration.MapEndpoints = endpoints => endpoints.MapGrpcService<CalendarServiceEndpoint>();
        registration.Search = (services, query, _) =>
            ValueTask.FromResult(
                services.GetRequiredService<CalendarStore>().SearchWorkspaceHits(query.Text, query.Limit)
            );
    }
}
