using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Rss;

internal sealed record FeedRecord(string Id, string Url, string DisplayName, string Space = IResourceAccess.LocalSpace)
{
    public string FeedTitle { get; init; } = string.Empty;
    public string ResolvedTitle => string.IsNullOrEmpty(DisplayName) ? DefaultTitle : DisplayName;
    private string DefaultTitle => string.IsNullOrWhiteSpace(FeedTitle) ? new Uri(Url).Host : FeedTitle;
    public DataReference Reference => new("rss.feed", Id, Space);
}
