using System.Globalization;
using System.Runtime.CompilerServices;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugin.TuiHub.Calendar;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal static class AudioCalendarSync
{
    internal const string CalendarPluginId = "lazytuihub.plugin.tuihub.calendar";
    private const string CalendarKey = "audio-listening";
    private const string CalendarColor = "#9B6BFF";

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void RecordCompletedWork(
        IServiceProvider services,
        string space,
        AudioWorkRecord work,
        DateTimeOffset finishedAt
    )
    {
        var ledger = services.GetService<ICalendarLedger>();
        if (ledger is null)
            return;

        var date = DateOnly.FromDateTime(finishedAt.UtcDateTime);
        var spec = new PluginCalendarSpec(
            PluginProject.Id,
            CalendarKey,
            "Audio Listening Log",
            new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "音频听完记录" },
            "Completed OSTs, voice works, drama CDs, and albums.",
            CalendarColor
        );

        var detailParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(work.ReleaseCode))
            detailParts.Add(work.ReleaseCode);
        if (!string.IsNullOrWhiteSpace(work.Circle))
            detailParts.Add(work.Circle);
        if (!string.IsNullOrWhiteSpace(work.Category))
            detailParts.Add(work.Category.ToUpperInvariant());

        var draft = new PluginCalendarEventDraft(
            Uid: string.Create(CultureInfo.InvariantCulture, $"audio-completed-{work.Id}-{date:yyyy-MM-dd}"),
            Summary: $"Finished listening: {work.Title}",
            AllDay: true,
            StartDate: date,
            EndDate: date.AddDays(1),
            Description: string.Join(" · ", detailParts),
            Uri: ResourceUri.InSpace(PluginProject.Id, space, AudioStore.Collection, work.Id),
            Categories: ["audio", work.Category]
        );

        ledger.UpsertPluginEvents(new PluginCalendarUpsertBatch(spec, [draft], PruneMissingEvents: false));
    }
}
