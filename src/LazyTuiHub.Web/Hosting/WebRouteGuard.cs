using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Web.Hosting;

public static class WebRouteGuard
{
    internal static bool IsReservedNonSpaPath(PathString path)
    {
        var value = path.Value;
        if (string.IsNullOrEmpty(value))
            return false;
        return HasPrefix(value, "/api") || value.StartsWith("/lazytuihub.", StringComparison.Ordinal);
    }

    public static bool IsPublicStaticOrSpaPath(PathString path) => !IsReservedNonSpaPath(path);

    internal static bool IsHashedAssetPath(PathString path) =>
        path.Value is { } value && value.StartsWith("/assets/", StringComparison.Ordinal);

    private static bool HasPrefix(string path, string segment) =>
        path.Equals(segment, StringComparison.Ordinal)
        || (
            path.Length > segment.Length
            && path.StartsWith(segment, StringComparison.Ordinal)
            && path[segment.Length] == '/'
        );
}
