using LazyTuiHub.Plugin.TuiHub.Gallery;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

internal sealed class SteamScreenshotScanner(IGalleryImageInspector inspector, SteamGalleryProbe probe)
    : IGalleryScanner
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png",
        ".jpg",
        ".jpeg",
        ".webp",
    };

    public string Id => "steam-screenshots";
    public string DisplayName => "Steam screenshots";
    public string Description =>
        "Discovers Steam userdata/*/760/remote/*/screenshots folders, imports screenshots.vdf captions, and links matching Steam games.";

    public GalleryScanBatch Scan(
        string rootPath,
        IReadOnlyDictionary<string, GalleryCachedFile>? knownFiles,
        CancellationToken token
    )
    {
        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
        if (!Directory.Exists(fullRoot))
            throw new DirectoryNotFoundException($"Directory '{fullRoot}' does not exist.");

        var unreadable = new List<string>();
        var groups = new List<GalleryScannedGroup>();
        var scannedFiles = 0;

        foreach (var file in EnumerateScreenshotFiles(fullRoot, unreadable, token))
        {
            token.ThrowIfCancellationRequested();
            GalleryScannedImage image;
            try
            {
                image = inspector.InspectOrReuse(file, knownFiles);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                continue;
            }

            scannedFiles++;
            groups.Add(CreateScreenshotGroup(fullRoot, file, image));
        }

        return new GalleryScanBatch(fullRoot, Id, groups, scannedFiles, unreadable);
    }

    private GalleryScannedGroup CreateScreenshotGroup(string fullRoot, FileInfo file, GalleryScannedImage image)
    {
        var hint = probe.Inspect(fullRoot, file);
        var caption = hint?.Caption ?? string.Empty;
        var provider = hint?.Provider ?? "steam";
        var externalId = hint?.ExternalId ?? string.Empty;
        var title = !string.IsNullOrWhiteSpace(caption) ? caption : Path.GetFileNameWithoutExtension(file.Name);
        return new GalleryScannedGroup(
            GroupKey: null,
            Category: hint?.Category ?? "Screenshot",
            Title: title,
            Creator: hint?.Creator ?? string.Empty,
            SourceUri: hint?.SourceUri ?? string.Empty,
            GameId: hint?.GameId ?? string.Empty,
            GameTitle: hint?.GameTitle ?? string.Empty,
            Provider: provider,
            ExternalId: externalId,
            Tags: hint?.Tags ?? [],
            CapturedAt: hint?.CapturedAt,
            Pages: [new GalleryScannedPage(0, file, image, caption, hint?.CapturedAt, provider, externalId)]
        );
    }

    private static IEnumerable<FileInfo> EnumerateScreenshotFiles(
        string fullRoot,
        List<string> unreadable,
        CancellationToken token
    )
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(fullRoot));

        while (pending.TryPop(out var dir))
        {
            token.ThrowIfCancellationRequested();
            FileSystemInfo[] entries;
            try
            {
                entries = dir.GetFileSystemInfos();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (string.Equals(dir.FullName, fullRoot, StringComparison.Ordinal))
                    throw;
                unreadable.Add(dir.FullName);
                continue;
            }

            foreach (var entry in entries.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase))
            {
                if ((entry.Attributes & FileAttributes.ReparsePoint) != FileAttributes.None)
                    continue;
                if (
                    entry is DirectoryInfo child
                    && !child.Name.StartsWith('.')
                    && !string.Equals(child.Name, "thumbnails", StringComparison.OrdinalIgnoreCase)
                )
                    pending.Push(child);
                else if (entry is FileInfo file && ImageExtensions.Contains(file.Extension))
                    yield return file;
            }
        }
    }
}
