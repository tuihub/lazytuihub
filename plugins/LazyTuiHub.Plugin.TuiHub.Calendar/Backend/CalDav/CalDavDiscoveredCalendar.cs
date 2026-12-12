namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record CalDavDiscoveredCalendar(
    string RemoteUri,
    string DisplayName,
    string Description,
    string Color,
    string Ctag,
    bool Writable
);
