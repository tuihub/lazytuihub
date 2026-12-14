using LazyTuiHub.Framework;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Net.Http.Headers;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal static class GalleryMediaEndpoints
{
    private static readonly string[] AllowedMethods = ["GET", "HEAD"];

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMethods("/media/thumbnails/{assetId}", AllowedMethods, ServeThumbnail);
        endpoints.MapMethods("/media/originals/{assetId}", AllowedMethods, ServeOriginal);
    }

    private static IResult ServeThumbnail(string assetId, GalleryStore store, GalleryThumbnailer thumbnailer) =>
        ExecuteMedia(store, assetId, location =>
        {
            var thumbPath = store.ThumbnailFilePath(location.Sha256);
            if (!File.Exists(thumbPath))
            {
                if (string.IsNullOrWhiteSpace(location.ActivePath) || !File.Exists(location.ActivePath))
                    return Results.NotFound();
                _ = thumbnailer.InspectAndCache(new FileInfo(location.ActivePath));
            }
            if (!File.Exists(thumbPath))
            {
                if (string.IsNullOrWhiteSpace(location.ActivePath) || !File.Exists(location.ActivePath))
                    return Results.NotFound();
                return Results.File(
                    location.ActivePath,
                    contentType: ContentTypeForFormat(location.Format, location.ActivePath),
                    enableRangeProcessing: true,
                    entityTag: new EntityTagHeaderValue($"\"{location.Sha256}\"")
                );
            }
            return Results.File(
                thumbPath,
                contentType: "image/jpeg",
                enableRangeProcessing: true,
                entityTag: new EntityTagHeaderValue($"\"{location.Sha256}-thumb\"")
            );
        });

    private static IResult ServeOriginal(string assetId, GalleryStore store) => ExecuteMedia(store, assetId, location =>
        {
            if (string.IsNullOrWhiteSpace(location.ActivePath) || !File.Exists(location.ActivePath))
                return Results.NotFound();
            return Results.File(
                location.ActivePath,
                contentType: ContentTypeForFormat(location.Format, location.ActivePath),
                enableRangeProcessing: true,
                entityTag: new EntityTagHeaderValue($"\"{location.Sha256}\"")
            );
        });

    private static IResult ExecuteMedia(
        GalleryStore store,
        string assetId,
        Func<GalleryStore.MediaAssetLocation, IResult> serve
    )
    {
        try
        {
            var location = store.ResolveMediaAsset(assetId);
            return serve(location);
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound();
        }
        catch (AccessRequiredException)
        {
            return Results.Unauthorized();
        }
        catch (AccessDeniedException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
    }

    private static string ContentTypeForFormat(string format, string path)
    {
        var key = !string.IsNullOrWhiteSpace(format)
            ? format.Trim().ToLowerInvariant()
            : Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        return key switch
        {
            "png" => "image/png",
            "jpg" or "jpeg" => "image/jpeg",
            "webp" => "image/webp",
            "gif" => "image/gif",
            "bmp" => "image/bmp",
            "tif" or "tiff" => "image/tiff",
            _ => "application/octet-stream",
        };
    }
}
