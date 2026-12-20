using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;

namespace LazyTuiHub.Plugin.TuiHub.Rss;

internal sealed class RssDetails(SqliteSpaceKvStore kv, TimeSpan? retention, TimeProvider clock)
{
    internal const string CollectionName = "fetch_details";
    private const string ResourceName = "details";

    public void Capture(RssFetchObservation observation)
    {
        if (!kv.Allows(ResourceName, AccessMode.Write))
            return;
        var now = clock.GetUtcNow();
        if (retention is not null)
            kv.DeleteExpired(CollectionName, now);
        kv.Put(
            CollectionName,
            Guid.NewGuid().ToString("D"),
            new FetchDetail(observation.Uri.AbsoluteUri, observation.Bytes, now),
            retention is { } duration ? now + duration : null,
            now,
            resource: ResourceName
        );
    }

    public void Capture(HttpDocument document) =>
        Capture(
            new RssFetchObservation(document.Source.Key, document.Uri, document.Content.Length, clock.GetUtcNow(), null)
        );

    public IReadOnlyList<StoredRecord<FetchDetail>> Read(bool includeExpired = false) =>
        kv.List<FetchDetail>(
            CollectionName,
            includeExpired: includeExpired,
            now: clock.GetUtcNow(),
            resource: ResourceName
        );

    public bool Keep(string key) => kv.Keep(CollectionName, key, resource: ResourceName);
}
