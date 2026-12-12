using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace LazyTuiHub.Web.Hosting;

internal static class WebShellHosting
{
    private const string IndexFile = "index.html";
    private const string NoCache = "no-cache";
    private const string ImmutableCache = "public, max-age=31536000, immutable";
    private static readonly string[] ReadMethods = [HttpMethods.Get, HttpMethods.Head];

    public static void Map(WebApplication app)
    {
        app.MapMethods("/plugins/{pluginId}/assets/{**path}", ReadMethods, ServePluginAssetAsync);
        app.MapFallback("{**path}", ServeHostShellAsync);
    }

    private static async Task ServePluginAssetAsync(
        HttpContext context,
        WebAssetStore assets,
        string pluginId,
        string? path
    )
    {
        var relative = path ?? string.Empty;
        var opened = assets.TryOpenPluginAsset(pluginId, relative, out var stream, out var etag);
        await using (stream)
        {
            if (!opened || stream is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            await WriteAssetAsync(context, stream, assets.ContentType(relative), etag, NoCache);
        }
    }

    private static async Task ServeHostShellAsync(HttpContext context, WebAssetStore assets)
    {
        if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        var requestPath = context.Request.Path;
        if (WebRouteGuard.IsReservedNonSpaPath(requestPath))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        var relative = requestPath.Value?.TrimStart('/') ?? string.Empty;
        if (relative.Length == 0)
            relative = IndexFile;

        var cacheControl = WebRouteGuard.IsHashedAssetPath(requestPath) ? ImmutableCache : NoCache;
        if (await TryServeShellAssetAsync(context, assets, relative, cacheControl))
            return;

        if (WebRouteGuard.IsHashedAssetPath(requestPath))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (!await TryServeShellAssetAsync(context, assets, IndexFile, NoCache))
            context.Response.StatusCode = StatusCodes.Status404NotFound;
    }

    private static async Task<bool> TryServeShellAssetAsync(
        HttpContext context,
        WebAssetStore assets,
        string relativePath,
        string cacheControl
    )
    {
        var opened = assets.TryOpen(relativePath, out var stream, out var etag);
        await using (stream)
        {
            if (!opened || stream is null)
                return false;
            await WriteAssetAsync(context, stream, assets.ContentType(relativePath), etag, cacheControl);
            return true;
        }
    }

    private static async Task WriteAssetAsync(
        HttpContext context,
        Stream stream,
        string contentType,
        string etag,
        string cacheControl
    )
    {
        context.Response.Headers.ETag = etag;
        context.Response.Headers.CacheControl = cacheControl;
        if (MatchesIfNoneMatch(context.Request, etag))
        {
            context.Response.StatusCode = StatusCodes.Status304NotModified;
            return;
        }
        context.Response.ContentType = contentType;
        if (stream.CanSeek)
            context.Response.ContentLength = stream.Length;
        if (HttpMethods.IsHead(context.Request.Method))
            return;
        await stream.CopyToAsync(context.Response.Body, context.RequestAborted);
    }

    private static bool MatchesIfNoneMatch(HttpRequest request, string etag)
    {
        if (!request.Headers.TryGetValue(HeaderNames.IfNoneMatch, out var raw) || raw.Count == 0)
            return false;
        if (!EntityTagHeaderValue.TryParseList(raw, out var tags))
            return false;
        var current = EntityTagHeaderValue.Parse(etag);
        return tags.Any(tag => tag.Equals(EntityTagHeaderValue.Any) || tag.Compare(current, useStrongComparison: true));
    }
}
