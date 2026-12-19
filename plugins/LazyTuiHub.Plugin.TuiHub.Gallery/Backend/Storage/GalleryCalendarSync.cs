using System.Globalization;
using System.Runtime.CompilerServices;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Calendar;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal static class GalleryCalendarSync
{
    internal const string CalendarPluginId = "lazytuihub.plugin.tuihub.calendar";
    private const string CalendarKey = "gallery-captures";
    private const string CalendarColor = "#5B8DEF";

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void SyncDailyFootprint(
        IServiceProvider services,
        string space,
        IReadOnlyList<GalleryItemRecord> items
    )
    {
        var ledger = services.GetService<ICalendarLedger>();
        if (ledger is null)
            return;

        var byDay = items
            .Where(item => item.CapturedAt.HasValue)
            .GroupBy(item => DateOnly.FromDateTime(item.CapturedAt!.Value.UtcDateTime))
            .OrderBy(group => group.Key)
            .ToArray();

        if (byDay.Length == 0)
            return;

        var spec = new PluginCalendarSpec(
            PluginProject.Id,
            CalendarKey,
            "Gallery Captures",
            new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "图库足迹" },
            "Daily summary of captured screenshots and dated artworks.",
            CalendarColor
        );

        var drafts = new List<PluginCalendarEventDraft>(byDay.Length);
        foreach (var group in byDay)
        {
            var date = group.Key;
            var screenshots = group.Count(item =>
                string.Equals(item.Category, GalleryScanner.ScreenshotCategory, StringComparison.OrdinalIgnoreCase)
            );
            var artworks = group.Count() - screenshots;
            var summary = FormatSummary(screenshots, artworks);
            var titles = string.Join(", ", group.Select(item => item.Title).Take(5));
            var itemsUri = ResourceUri.InSpace(PluginProject.Id, space, GalleryStore.Collection);

            drafts.Add(
                new PluginCalendarEventDraft(
                    Uid: $"gallery-day-{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}",
                    Summary: summary,
                    AllDay: true,
                    StartDate: date,
                    EndDate: date.AddDays(1),
                    Description: titles,
                    Uri: itemsUri,
                    Categories: ["gallery"]
                )
            );
        }

        ledger.UpsertPluginEvents(new PluginCalendarUpsertBatch(spec, drafts, PruneMissingEvents: true));
    }

    private static string FormatSummary(int screenshots, int artworks)
    {
        if (screenshots > 0 && artworks > 0)
            return string.Create(
                CultureInfo.InvariantCulture,
                $"Gallery: {screenshots} screenshot(s), {artworks} artwork(s)"
            );
        if (screenshots > 0)
            return string.Create(CultureInfo.InvariantCulture, $"Captured {screenshots} screenshot(s)");
        return string.Create(CultureInfo.InvariantCulture, $"Added {artworks} dated artwork(s)");
    }
}
