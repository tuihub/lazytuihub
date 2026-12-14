using LazyTuiHub.Framework;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal static class AudioMediaEndpoints
{
    private static readonly string[] MediaHttpMethods = ["GET", "HEAD"];

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMethods("/media/tracks/{trackId}", MediaHttpMethods, StreamTrack);
        endpoints.MapMethods("/media/covers/{workId}", MediaHttpMethods, ServeCover);
        endpoints.MapMethods("/media/attachments/{attachmentId}", MediaHttpMethods, ServeAttachment);
    }

    private static IResult StreamTrack(string trackId, AudioStore store) =>
        Guarded(() =>
        {
            var location = store.ResolveTrackMedia(trackId);
            if (!File.Exists(location.FilePath))
                return Results.NotFound();
            return Results.File(
                location.FilePath,
                contentType: AudioMimeType(location.Format, location.FilePath),
                enableRangeProcessing: true
            );
        });

    private static IResult ServeCover(string workId, AudioStore store) =>
        Guarded(() =>
        {
            var location = store.ResolveWorkCover(workId);
            if (!File.Exists(location.CoverPath))
                return Results.NotFound();
            return Results.File(
                location.CoverPath,
                contentType: AttachmentMimeType(Path.GetExtension(location.CoverPath), location.CoverPath),
                enableRangeProcessing: true
            );
        });

    private static IResult ServeAttachment(string attachmentId, AudioStore store) =>
        Guarded(() =>
        {
            var location = store.ResolveAttachmentFile(attachmentId);
            if (!File.Exists(location.Attachment.FilePath))
                return Results.NotFound();
            return Results.File(
                location.Attachment.FilePath,
                contentType: AttachmentMimeType(location.Attachment.Format, location.Attachment.FilePath),
                enableRangeProcessing: true
            );
        });

    private static IResult Guarded(Func<IResult> action)
    {
        try
        {
            return action();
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

    private static string AudioMimeType(string format, string path)
    {
        var ext = !string.IsNullOrWhiteSpace(format)
            ? format.TrimStart('.').ToLowerInvariant()
            : Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        return ext switch
        {
            "wav" => "audio/wav",
            "flac" => "audio/flac",
            "mp3" => "audio/mpeg",
            "ogg" => "audio/ogg",
            "opus" => "audio/ogg",
            "m4a" => "audio/mp4",
            "aac" => "audio/aac",
            _ => "application/octet-stream",
        };
    }

    private static string AttachmentMimeType(string format, string path)
    {
        var ext = !string.IsNullOrWhiteSpace(format)
            ? format.TrimStart('.').ToLowerInvariant()
            : Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        return ext switch
        {
            "jpg" or "jpeg" => "image/jpeg",
            "png" => "image/png",
            "webp" => "image/webp",
            "pdf" => "application/pdf",
            "lrc" or "vtt" or "srt" or "txt" => "text/plain; charset=utf-8",
            _ => "application/octet-stream",
        };
    }
}
