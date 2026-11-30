namespace LazyTuiHub.Plugin.TuiHub.Articles;

internal sealed record ArticleQuery(
    string? Source = null,
    bool? Read = null,
    long BeforeSequence = long.MaxValue,
    long Count = long.MaxValue,
    string? BeforeDate = null,
    string? Text = null,
    string? Since = null
);
