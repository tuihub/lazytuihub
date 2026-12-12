using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Web.Hosting;

public static class WebRouteGuard
{
    internal static bool IsPluginUiAssetPath(PathString path)
    {
        var value = path.Value;
        if (string.IsNullOrEmpty(value) || !value.StartsWith("/plugins/", StringComparison.Ordinal))
            return false;
        var remainder = value.AsSpan("/plugins/".Length);
        var separator = remainder.IndexOf('/');
        if (separator <= 0)
            return false;
        var afterPlugin = remainder[(separator + 1)..];
        return afterPlugin.StartsWith("ui/", StringComparison.Ordinal) && afterPlugin.Length > "ui/".Length;
    }

    internal static bool IsReservedNonSpaPath(PathString path)
    {
        var value = path.Value;
        if (string.IsNullOrEmpty(value))
            return false;
        return HasPrefix(value, "/v1")
            || HasPrefix(value, "/api")
            || HasPrefix(value, "/plugins")
            || value.StartsWith("/lazytuihub.", StringComparison.Ordinal);
    }

    public static bool IsPublicStaticOrSpaPath(PathString path)
    {
        if (IsPluginUiAssetPath(path))
            return true;
        return !IsReservedNonSpaPath(path);
    }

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
