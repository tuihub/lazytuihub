using System.Globalization;
using System.Text.Json;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Navigation;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop;

internal static class ReaderQueries
{
    public static string Today =>
        "publish_time >= "
        + JsonSerializer.Serialize(new DateTimeOffset(DateTime.Today).ToString("O", CultureInfo.InvariantCulture));

    public static ArticleListQuery ForScope(FeedItemModel? scope, string readFilter, string searchText)
    {
        var parts = new List<string>();
        if (scope?.Kind == ReaderScopeKind.Unread || readFilter is "Unread")
            parts.Add("read = false");
        else if (readFilter is "Read")
            parts.Add("read = true");
        if (scope?.Kind == ReaderScopeKind.Today)
            parts.Add(Today);
        if (!string.IsNullOrWhiteSpace(searchText))
            parts.Add(JsonSerializer.Serialize(searchText.Trim()));
        return new(scope?.Kind == ReaderScopeKind.Source ? scope.Name : null, string.Join(" AND ", parts));
    }
}
