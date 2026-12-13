namespace LazyTuiHub.Plugin.TuiHub.Rss;

internal sealed record RssFetchObservation(
    string FeedId,
    Uri Uri,
    int Bytes,
    DateTimeOffset FetchedAt,
    string? FeedTitle
);
