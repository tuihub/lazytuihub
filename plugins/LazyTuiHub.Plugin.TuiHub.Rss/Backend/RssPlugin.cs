using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Plugin.TuiHub.Rss.Api;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Rss;

internal sealed class RssPlugin : IApplicationPlugin
{
    private static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(15);

    public void Configure(PluginRegistration registration)
    {
        var interval =
            registration.Settings.ValueKind == JsonValueKind.Object
            && registration.Settings.TryGetProperty("refreshInterval", out var setting)
                ? TimeSpan.Parse(setting.GetString()!, CultureInfo.InvariantCulture)
                : registration.Configuration.GetValue<TimeSpan?>("refresh-interval") ?? DefaultInterval;
        if (interval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(registration), "Refresh interval must be positive.");

        var retention =
            registration.Settings.ValueKind == JsonValueKind.Object
            && registration.Settings.TryGetProperty("detailRetention", out var duration)
            && duration.ValueKind != JsonValueKind.Null
                ? TimeSpan.Parse(duration.GetString()!, CultureInfo.InvariantCulture)
                : (TimeSpan?)null;
        if (retention is { } configured && configured <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(registration), "Detail retention must be positive.");

        var db = registration.AddSqliteDatabase([
            MigrationStep.Sql(
                "20261213_01_feeds",
                """
                CREATE TABLE feeds (
                    id TEXT NOT NULL,
                    account_id TEXT NOT NULL,
                    url TEXT NOT NULL,
                    display_name TEXT NOT NULL,
                    feed_title TEXT NOT NULL DEFAULT '',
                    request_id TEXT,
                    PRIMARY KEY(account_id, id),
                    UNIQUE(account_id, url),
                    UNIQUE(account_id, request_id)
                );
                """
            ),
        ]);
        var feedsNode = registration.SpaceNode.Child(RssStore.CollectionName);
        var detailsNode = registration.SpaceNode.Child(RssDetails.ResourceName);
        var kv = new SqliteKvStore(db).Scoped(registration.SpaceNode);

        registration.Services.AddSingleton(_ => new RssStore(db, feedsNode));
        registration.Services.AddSingleton(_ => new RssDetails(kv, retention, TimeProvider.System, detailsNode));
        registration.Services.AddSingleton(services => new RssOperations(
            services.GetRequiredService<IWorkflowExecutor>(),
            interval
        ));
        registration.Services.AddSingleton<IRssApi>(services => new RssApplication(
            services.GetRequiredService<RssOperations>(),
            services.GetRequiredService<RssStore>(),
            services.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(),
            services.GetRequiredService<Microsoft.Extensions.Logging.ILogger<RssApplication>>(),
            feedsNode,
            services.GetService<IWebEventBroadcaster>()
        ));
        registration.Services.AddSingleton(services => new FeedSubscriptions(
            services.GetRequiredService<RssStore>(),
            services.GetRequiredService<IRssApi>()
        ));
        registration.Services.AddSingleton<RssRefreshWorker>();
        registration.DataTypes.Add("rss.feed");
        registration.RegisterNodes = (nodes, services) =>
            RssModule.Register(
                nodes,
                services.GetRequiredService<RssStore>(),
                services.GetRequiredService<RssDetails>(),
                services.GetService<IWebEventBroadcaster>()
            );
        foreach (var workflow in RssModule.Pipelines(interval))
            registration.Workflows.Add(workflow);
        registration.Tasks.Add(
            new("rss.refresh", ["rss.ingest"], (services, token) =>
                services.GetRequiredService<RssRefreshWorker>().RunAsync(token)
            )
        );
        registration.AddCapabilities<LocalFeedOperations>("rss");
        registration.MapEndpoints = endpoints => endpoints.MapGrpcService<RssServiceEndpoint>();
        registration.Search = (services, query, _) =>
            ValueTask.FromResult(services.GetRequiredService<RssStore>().SearchWorkspaceHits(query.Text, query.Limit));
    }
}
