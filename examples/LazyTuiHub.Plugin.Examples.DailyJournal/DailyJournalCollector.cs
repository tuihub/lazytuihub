using System.Runtime.CompilerServices;
using Google.Protobuf.WellKnownTypes;
using LazyTuiHub.Api.Articles.V1;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Plugin.TuiHub.Calendar;
using LazyTuiHub.Plugin.TuiHub.Calendar.Api;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal sealed class DailyJournalCollector(
    IServiceProvider services,
    ResourceNode spaceNode,
    bool hasCalendarPeer,
    bool hasArticlesPeer
)
{
    private const string CalendarSource = "calendar";
    private const string ArticlesSource = "articles";
    private const string MilestoneUidPrefix = "daily-journal-";
    private const string MilestoneCalendarKey = "daily-journal";
    private const int ArticleScanPageSize = 30;

    private readonly ResourceNode spaceNode = spaceNode;

    public async Task<JournalDraft> CollectAsync(string dateKey, CancellationToken cancellationToken)
    {
        var date = DailyJournalDates.ParseExact(dateKey);
        var dayStartUtc = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var dayEndUtc = dayStartUtc.AddDays(1);
        var space = spaceNode.CurrentSpace;
        var activities = new List<JournalActivityItem>();

        if (hasCalendarPeer)
            await CollectCalendarActivitiesAsync(activities, space, dateKey, dayStartUtc, dayEndUtc, cancellationToken);
        if (hasArticlesPeer)
            await CollectArticleActivitiesAsync(activities, space, dayStartUtc, dayEndUtc, cancellationToken);

        return new(dateKey, space, activities);
    }

    public void TrySyncCalendarMilestone(JournalEntry entry)
    {
        if (!hasCalendarPeer)
            return;
        try
        {
            SyncCalendarMilestoneCore(entry);
        }
        catch (AccessDeniedException)
        {
            // Calendar write permission is optional for journal generation.
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private async Task CollectCalendarActivitiesAsync(
        List<JournalActivityItem> target,
        string space,
        string dateKey,
        DateTimeOffset dayStartUtc,
        DateTimeOffset dayEndUtc,
        CancellationToken cancellationToken
    )
    {
        var calendarApi = services.GetService<ICalendarApi>();
        if (calendarApi is null)
            return;

        QueryOccurrencesResponse response;
        try
        {
            response = await calendarApi.QueryOccurrencesAsync(
                new QueryOccurrencesRequest
                {
                    RangeStartTime = Timestamp.FromDateTimeOffset(dayStartUtc),
                    RangeEndTime = Timestamp.FromDateTimeOffset(dayEndUtc),
                    ViewerTimeZone = "UTC",
                },
                cancellationToken
            );
        }
        catch (AccessDeniedException)
        {
            return;
        }

        foreach (var occurrence in response.Occurrences)
        {
            if (occurrence.IcalUid.StartsWith(MilestoneUidPrefix, StringComparison.Ordinal))
                continue;

            var title = string.IsNullOrWhiteSpace(occurrence.Summary) ? occurrence.CalendarEvent : occurrence.Summary;
            var resourceUri = ResolveCalendarResourceUri(space, dateKey, occurrence);
            target.Add(
                new(
                    CalendarSource,
                    title,
                    occurrence.Description,
                    resourceUri,
                    occurrence.StartTime?.ToDateTimeOffset()
                )
            );
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private async Task CollectArticleActivitiesAsync(
        List<JournalActivityItem> target,
        string space,
        DateTimeOffset dayStartUtc,
        DateTimeOffset dayEndUtc,
        CancellationToken cancellationToken
    )
    {
        var articleApi = services.GetService<IArticleApi>();
        if (articleApi is null)
            return;

        ListArticlesResponse response;
        try
        {
            response = await articleApi.ListArticlesAsync(
                new ListArticlesRequest { PageSize = ArticleScanPageSize },
                cancellationToken
            );
        }
        catch (AccessDeniedException)
        {
            return;
        }

        foreach (var article in response.Articles)
        {
            var publishedAt = article.PublishTime?.ToDateTimeOffset();
            var inWindow = publishedAt is not null
                ? publishedAt >= dayStartUtc && publishedAt < dayEndUtc
                : article.Read;
            if (!inWindow)
                continue;

            var title = string.IsNullOrWhiteSpace(article.Title) ? article.Name : article.Title;
            var resourceUri = ResourceUri.InSpace(PluginProject.Articles, space, article.Name.Split('/'));
            target.Add(new(ArticlesSource, title, article.Source, resourceUri, publishedAt));
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void SyncCalendarMilestoneCore(JournalEntry entry)
    {
        var ledger = services.GetService<ICalendarLedger>();
        if (ledger is null)
            return;

        var date = DailyJournalDates.ParseExact(entry.Date);
        var spec = new PluginCalendarSpec(
            PluginProject.Id,
            MilestoneCalendarKey,
            "Daily Journal",
            LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "每日总结" },
            Description: "Generated daily journal summaries",
            Color: "#0f766e"
        );
        var milestone = new PluginCalendarEventDraft(
            Uid: MilestoneUidPrefix + entry.Date,
            Summary: $"Daily Journal ({entry.Date})",
            AllDay: true,
            StartDate: date,
            EndDate: date.AddDays(1),
            Description: entry.Summary,
            Uri: entry.ResourceUri,
            Categories: ["journal"]
        );
        ledger.UpsertPluginEvents(new(spec, [milestone]));
    }

    private static string ResolveCalendarResourceUri(string space, string dateKey, CalendarOccurrence occurrence)
    {
        if (occurrence.Uri.StartsWith(ResourceUri.Prefix, StringComparison.Ordinal))
            return occurrence.Uri;
        if (!string.IsNullOrWhiteSpace(occurrence.CalendarEvent))
        {
            var baseUri = ResourceUri.InSpace(PluginProject.Calendar, space, occurrence.CalendarEvent.Split('/'));
            return $"{baseUri}?date={Uri.EscapeDataString(dateKey)}";
        }
        return ResourceUri.InSpace(PluginProject.Calendar, space, "calendars");
    }
}
