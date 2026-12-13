using System.Globalization;
using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Rss;

internal static class RssModule
{
    private const string Module = "rss";
    private const string ObservationPort = "observation";
    private const string ParseNode = "parse";

    public static void Register(
        NodeRegistration registry,
        RssStore store,
        RssDetails details,
        IWebEventBroadcaster? broadcaster = null
    )
    {
        StreamNodes.Transform<TimerTick, FetchRequest>(registry, "rss.feed-requests", Module, (_, context, _) =>
            store
                .ReadFeeds(context.Run.Input as FeedSelection ?? new())
                .Select(feed => new DataPacket<FetchRequest>(new(new(feed.Url), feed.Reference), feed.Reference))
                .ToAsyncEnumerable()
        );
        registry.RegisterRepeatableMultiPort(
            new(
                "rss.parse",
                Module,
                [PortDescriptor.Stream<HttpDocument>(StreamNodes.Input)],
                [
                    PortDescriptor.Stream<ArticleDraft>(StreamNodes.Output),
                    PortDescriptor.Stream<RssFetchObservation>(ObservationPort),
                ]
            ),
            (input, _, token) =>
            {
                var document = ((DataPacket<HttpDocument>)input.Packet).Value;
                string? title = null;
                var outputs = new List<PortPacket>();
                foreach (var article in FeedParser.Parse(document, observed => title = observed, token))
                    outputs.Add(new(StreamNodes.Output, new DataPacket<ArticleDraft>(article, document.Source)));
                outputs.Add(
                    new(
                        ObservationPort,
                        new DataPacket<RssFetchObservation>(
                            new(
                                document.Source.Key,
                                document.Uri,
                                document.Content.Length,
                                DateTimeOffset.UtcNow,
                                title
                            ),
                            document.Source
                        )
                    )
                );
                return Task.FromResult<IReadOnlyList<PortPacket>>(outputs);
            }
        );
        registry.Register(
            new("rss.record-fetch", Module, [PortDescriptor.Stream<RssFetchObservation>(StreamNodes.Input)], []),
            async (context, token) =>
            {
                var observed = false;
                await foreach (var item in context.ReadEventsAsync())
                {
                    token.ThrowIfCancellationRequested();
                    var observation = ((DataPacket<RssFetchObservation>)((StreamInput)item).Packet).Value;
                    details.Capture(observation);
                    if (!string.IsNullOrWhiteSpace(observation.FeedTitle))
                        store.CaptureTitle(observation.FeedId, observation.FeedTitle);
                    observed = true;
                }
                if (observed)
                    broadcaster?.Publish(PluginProject.Articles, "feeds.changed");
            }
        );
    }

    public static IEnumerable<PipelineDefinition> Pipelines(TimeSpan refreshInterval)
    {
        yield return new(
            "rss.ingest",
            [
                PipelineNode.Create(
                    "timer",
                    "builtin.timer",
                    new { interval = refreshInterval.ToString("c", CultureInfo.InvariantCulture) },
                    pluginId: PluginProject.Core
                ),
                PipelineNode.Create("feeds", "rss.feed-requests"),
                PipelineNode.Create("fetch", "builtin.http-fetch", pluginId: PluginProject.Core),
                PipelineNode.Create(ParseNode, "rss.parse"),
                PipelineNode.Create("record", "rss.record-fetch"),
                PipelineNode.Create("store", "articles.store", pluginId: PluginProject.Articles),
            ],
            [
                new("timer", StreamNodes.Output, "feeds", StreamNodes.Input),
                new("feeds", StreamNodes.Output, "fetch", StreamNodes.Input),
                new("fetch", StreamNodes.Output, ParseNode, StreamNodes.Input),
                new(ParseNode, ObservationPort, "record", StreamNodes.Input),
                new(ParseNode, StreamNodes.Output, "store", StreamNodes.Input),
            ],
            Outputs: [new("store", StreamNodes.Output)]
        );
    }
}
