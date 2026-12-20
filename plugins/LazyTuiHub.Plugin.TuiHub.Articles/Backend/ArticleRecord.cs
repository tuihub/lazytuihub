using LazyTuiHub.Plugin.TuiHub.Articles.Api;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Articles;

internal sealed record ArticleRecord(
    long Sequence,
    string Id,
    ArticleDraft Article,
    bool IsRead,
    string Space = IResourceAccess.LocalSpace
)
{
    public DataReference Reference => new("articles.article", Id, Space);
}
