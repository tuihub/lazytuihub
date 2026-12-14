using System.Globalization;
using System.Text.RegularExpressions;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed partial class GalleryScanner(
    IGalleryImageInspector imageInspector,
    IEnumerable<IGallerySourceProbe> probes,
    string scannerId,
    string displayName,
    string description
) : IGalleryScanner
{
    internal const string DiscoverScanner = "discover";
    internal const string ArtbooksScanner = "artbooks";
    internal const string FolderScanner = "folder";
    internal const string DefaultCategory = "Artwork";
    internal const string ScreenshotCategory = "Screenshot";

    internal static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png",
        ".jpg",
        ".jpeg",
        ".webp",
        ".gif",
        ".bmp",
    };

    private static readonly HashSet<string> SkippedDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "$RECYCLE.BIN",
        "System Volume Information",
        "@eaDir",
        "thumbnails",
    };

    private readonly IGallerySourceProbe[] orderedProbes = probes.OrderBy(p => p.Order).ToArray();

    public string Id => scannerId;
    public string DisplayName => displayName;
    public string Description => description;

    public static GalleryScanner CreateDiscover(
        IGalleryImageInspector inspector,
        IEnumerable<IGallerySourceProbe> probes
    ) =>
        new(
            inspector,
            probes,
            DiscoverScanner,
            "Discover local images",
            "Recursively indexes images, runs active extension probes, reads PNG/JSON sidecar metadata, and folds _p0/_p1 multi-page sets."
        );

    public static GalleryScanner CreateArtbooks(
        IGalleryImageInspector inspector,
        IEnumerable<IGallerySourceProbe> probes
    ) =>
        new(
            inspector,
            probes,
            ArtbooksScanner,
            "Multi-page folders",
            "Groups each leaf folder containing two or more images into one ordered multi-page item."
        );

    public static GalleryScanner CreateFolder(
        IGalleryImageInspector inspector,
        IEnumerable<IGallerySourceProbe> probes
    ) =>
        new(
            inspector,
            probes,
            FolderScanner,
            "Flat folder",
            "Indexes every discovered image individually without heuristic multi-page grouping."
        );

    public GalleryScanBatch Scan(
        string rootPath,
        IReadOnlyDictionary<string, GalleryCachedFile>? knownFiles,
        CancellationToken token
    )
    {
        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
        if (!Directory.Exists(fullRoot))
            throw new DirectoryNotFoundException($"Directory '{fullRoot}' does not exist.");

        var (filesByDirectory, unreadable) = CollectImageFiles(fullRoot, token);
        var groups = new List<GalleryScannedGroup>();
        var scannedFiles = 0;

        foreach (var (directoryPath, files) in filesByDirectory.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();
            var built = BuildDirectoryGroups(fullRoot, directoryPath, files, knownFiles, token);
            groups.AddRange(built.Groups);
            scannedFiles += built.ScannedFiles;
        }

        return new GalleryScanBatch(fullRoot, Id, groups, scannedFiles, unreadable);
    }

    private static (Dictionary<string, List<FileInfo>> FilesByDirectory, List<string> Unreadable) CollectImageFiles(
        string fullRoot,
        CancellationToken token
    )
    {
        var unreadable = new List<string>();
        var filesByDirectory = new Dictionary<string, List<FileInfo>>(StringComparer.Ordinal);
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(fullRoot));

        while (pending.TryPop(out var directory))
        {
            token.ThrowIfCancellationRequested();
            CollectFromDirectory(directory, fullRoot, pending, filesByDirectory, unreadable, token);
        }

        return (filesByDirectory, unreadable);
    }

    private static void CollectFromDirectory(
        DirectoryInfo directory,
        string fullRoot,
        Stack<DirectoryInfo> pending,
        Dictionary<string, List<FileInfo>> filesByDirectory,
        List<string> unreadable,
        CancellationToken token
    )
    {
        try
        {
            var imageFiles = new List<FileInfo>();
            foreach (var entry in directory.EnumerateFileSystemInfos())
            {
                token.ThrowIfCancellationRequested();
                if ((entry.Attributes & FileAttributes.ReparsePoint) != FileAttributes.None)
                    continue;

                if (entry is DirectoryInfo childDir && ShouldVisitDirectory(childDir))
                    pending.Push(childDir);
                else if (entry is FileInfo file && SupportedExtensions.Contains(file.Extension))
                    imageFiles.Add(file);
            }

            if (imageFiles.Count > 0)
                filesByDirectory[directory.FullName] = imageFiles;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (string.Equals(directory.FullName, fullRoot, StringComparison.Ordinal))
                throw;
            unreadable.Add(directory.FullName);
        }
    }

    private (List<GalleryScannedGroup> Groups, int ScannedFiles) BuildDirectoryGroups(
        string rootPath,
        string directoryPath,
        List<FileInfo> files,
        IReadOnlyDictionary<string, GalleryCachedFile>? knownFiles,
        CancellationToken token
    )
    {
        var candidates = InspectDirectoryCandidates(rootPath, files, knownFiles, token);
        if (string.Equals(Id, ArtbooksScanner, StringComparison.Ordinal) && candidates.Count >= 2)
            return ([CreateFolderSetGroup(directoryPath, candidates)], candidates.Count);

        var (grouped, singles) = PartitionCandidates(directoryPath, candidates);
        var result = new List<GalleryScannedGroup>();
        AppendMultiPageGroups(grouped, singles, result);
        AppendSingleGroups(singles, result);
        return (result, candidates.Count);
    }

    private List<ScannedFileCandidate> InspectDirectoryCandidates(
        string rootPath,
        List<FileInfo> files,
        IReadOnlyDictionary<string, GalleryCachedFile>? knownFiles,
        CancellationToken token
    )
    {
        var candidates = new List<ScannedFileCandidate>();
        foreach (var file in files.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            GalleryScannedImage image;
            try
            {
                image = imageInspector.InspectOrReuse(file, knownFiles);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                continue;
            }

            var hint = MergeHints(InspectWithProbes(rootPath, file), GalleryLocalMetadataReader.Read(file));
            var filenameTime = TryParseGenericScreenshotTimestamp(file.Name);
            var capturedAt = hint?.CapturedAt ?? filenameTime;
            var fallbackCategory = filenameTime.HasValue ? ScreenshotCategory : DefaultCategory;
            var category = !string.IsNullOrWhiteSpace(hint?.Category) ? hint.Category.Trim() : fallbackCategory;
            var (stem, pageOrder) = ParseMultiPageFileName(Path.GetFileNameWithoutExtension(file.Name));

            candidates.Add(
                new ScannedFileCandidate(
                    file,
                    image,
                    category,
                    hint?.Provider ?? string.Empty,
                    hint?.ExternalId ?? string.Empty,
                    hint?.Creator ?? string.Empty,
                    hint?.SourceUri ?? string.Empty,
                    hint?.GameId ?? string.Empty,
                    hint?.GameTitle ?? string.Empty,
                    hint?.Tags ?? [],
                    hint?.GroupKey,
                    hint?.GroupTitle,
                    hint?.Caption ?? string.Empty,
                    capturedAt,
                    stem,
                    pageOrder
                )
            );
        }
        return candidates;
    }

    private static GalleryScannedGroup CreateFolderSetGroup(string directoryPath, List<ScannedFileCandidate> candidates)
    {
        var folderTitle = Path.GetFileName(directoryPath);
        if (string.IsNullOrWhiteSpace(folderTitle))
            folderTitle = directoryPath;
        var ordered = candidates.OrderBy(c => c.File.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        return BuildGroupFromCandidates($"folder-set:{directoryPath}", folderTitle, ordered);
    }

    private (
        Dictionary<string, List<ScannedFileCandidate>> Grouped,
        List<ScannedFileCandidate> Singles
    ) PartitionCandidates(string directoryPath, List<ScannedFileCandidate> candidates)
    {
        var grouped = new Dictionary<string, List<ScannedFileCandidate>>(StringComparer.Ordinal);
        var singles = new List<ScannedFileCandidate>();

        foreach (var candidate in candidates)
        {
            if (string.Equals(Id, FolderScanner, StringComparison.Ordinal))
                singles.Add(candidate);
            else if (!string.IsNullOrWhiteSpace(candidate.GroupKey))
                AddGrouped(grouped, $"probe:{candidate.GroupKey}", candidate);
            else if (string.Equals(Id, DiscoverScanner, StringComparison.Ordinal) && candidate.PageOrder.HasValue)
                AddGrouped(grouped, $"pages:{directoryPath}:{candidate.Stem.ToLowerInvariant()}", candidate);
            else
                singles.Add(candidate);
        }

        return (grouped, singles);
    }

    private static void AppendMultiPageGroups(
        Dictionary<string, List<ScannedFileCandidate>> grouped,
        List<ScannedFileCandidate> singles,
        List<GalleryScannedGroup> result
    )
    {
        foreach (var (key, members) in grouped)
        {
            if (members.Count == 1)
            {
                singles.Add(members[0]);
                continue;
            }

            var ordered = members
                .OrderBy(m => m.PageOrder ?? int.MaxValue)
                .ThenBy(m => m.File.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var first = ordered[0];
            var title = string.IsNullOrWhiteSpace(first.GroupTitle) ? CleanTitle(first.Stem) : first.GroupTitle;
            result.Add(BuildGroupFromCandidates(key, title, ordered));
        }
    }

    private static GalleryScannedGroup BuildGroupFromCandidates(
        string groupKey,
        string title,
        ScannedFileCandidate[] ordered
    ) =>
        new(
            GroupKey: groupKey,
            Category: ordered[0].Category,
            Title: title,
            Creator: FirstNonEmpty(ordered.Select(c => c.Creator)),
            SourceUri: FirstNonEmpty(ordered.Select(c => c.SourceUri)),
            GameId: FirstNonEmpty(ordered.Select(c => c.GameId)),
            GameTitle: FirstNonEmpty(ordered.Select(c => c.GameTitle)),
            Provider: FirstNonEmpty(ordered.Select(c => c.Provider)),
            ExternalId: FirstNonEmpty(ordered.Select(c => c.ExternalId)),
            Tags: ordered.SelectMany(c => c.Tags).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            CapturedAt: ordered.Select(c => c.CapturedAt).FirstOrDefault(t => t is not null),
            Pages: ordered
                .Select(
                    (candidate, index) =>
                        new GalleryScannedPage(
                            index,
                            candidate.File,
                            candidate.Image,
                            candidate.Caption,
                            candidate.CapturedAt,
                            candidate.Provider,
                            candidate.ExternalId
                        )
                )
                .ToArray()
        );

    private static void AppendSingleGroups(List<ScannedFileCandidate> singles, List<GalleryScannedGroup> result)
    {
        foreach (var single in singles)
        {
            var title = !string.IsNullOrWhiteSpace(single.Caption)
                ? single.Caption
                : CleanTitle(Path.GetFileNameWithoutExtension(single.File.Name));
            result.Add(
                new GalleryScannedGroup(
                    GroupKey: null,
                    Category: single.Category,
                    Title: title,
                    Creator: single.Creator,
                    SourceUri: single.SourceUri,
                    GameId: single.GameId,
                    GameTitle: single.GameTitle,
                    Provider: single.Provider,
                    ExternalId: single.ExternalId,
                    Tags: single.Tags,
                    CapturedAt: single.CapturedAt,
                    Pages:
                    [
                        new GalleryScannedPage(
                            0,
                            single.File,
                            single.Image,
                            single.Caption,
                            single.CapturedAt,
                            single.Provider,
                            single.ExternalId
                        ),
                    ]
                )
            );
        }
    }

    private GalleryObservationHint? InspectWithProbes(string rootPath, FileInfo file)
    {
        GalleryObservationHint? merged = null;
        foreach (var probe in orderedProbes)
            merged = MergeHints(merged, probe.Inspect(rootPath, file));
        return merged;
    }

    private static GalleryObservationHint? MergeHints(GalleryObservationHint? primary, GalleryObservationHint? fallback)
    {
        if (primary is null)
            return fallback;
        if (fallback is null)
            return primary;
        var tags =
            primary.Tags is { Count: > 0 } && fallback.Tags is { Count: > 0 }
                ? primary.Tags.Concat(fallback.Tags).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
                : primary.Tags ?? fallback.Tags;
        return new GalleryObservationHint(
            Provider: primary.Provider ?? fallback.Provider,
            ExternalId: primary.ExternalId ?? fallback.ExternalId,
            Category: primary.Category ?? fallback.Category,
            Creator: primary.Creator ?? fallback.Creator,
            Tags: tags,
            SourceUri: primary.SourceUri ?? fallback.SourceUri,
            GameId: primary.GameId ?? fallback.GameId,
            GameTitle: primary.GameTitle ?? fallback.GameTitle,
            GroupKey: primary.GroupKey ?? fallback.GroupKey,
            GroupTitle: primary.GroupTitle ?? fallback.GroupTitle,
            Caption: primary.Caption ?? fallback.Caption,
            CapturedAt: primary.CapturedAt ?? fallback.CapturedAt
        );
    }

    private static (string Stem, int? PageOrder) ParseMultiPageFileName(string fileNameWithoutExtension)
    {
        var match = MultiPagePattern().Match(fileNameWithoutExtension);
        if (
            match.Success
            && int.TryParse(match.Groups["page"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var page)
        )
            return (match.Groups["stem"].Value, page);
        return (fileNameWithoutExtension, null);
    }

    private static DateTimeOffset? TryParseGenericScreenshotTimestamp(string fileName)
    {
        var match = GenericScreenshotTimePattern().Match(fileName);
        if (!match.Success)
            return null;

        var compact = string.Concat(
            match.Groups["y"].Value,
            match.Groups["m"].Value,
            match.Groups["d"].Value,
            match.Groups["hh"].Value,
            match.Groups["mm"].Value,
            match.Groups["ss"].Value
        );
        return DateTimeOffset.TryParseExact(
            compact,
            "yyyyMMddHHmmss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed
        )
            ? parsed
            : null;
    }

    internal static string CleanTitle(string raw)
    {
        var cleaned = raw.Replace('_', ' ').Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? raw : cleaned;
    }

    private static string FirstNonEmpty(IEnumerable<string> values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? string.Empty;

    private static bool ShouldVisitDirectory(DirectoryInfo directory) =>
        !directory.Name.StartsWith('.') && !SkippedDirectories.Contains(directory.Name);

    private static void AddGrouped(
        Dictionary<string, List<ScannedFileCandidate>> grouped,
        string key,
        ScannedFileCandidate candidate
    )
    {
        if (!grouped.TryGetValue(key, out var list))
        {
            list = [];
            grouped[key] = list;
        }
        list.Add(candidate);
    }

    [GeneratedRegex(
        @"\A(?<stem>.+?)_p(?<page>\d{1,4})(?:_master\d+)?\z",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex MultiPagePattern();

    [GeneratedRegex(
        @"(?:screenshot|screen_?shot|capture)[_\-\s]*(?<y>\d{4})[_\-]?(?<m>\d{2})[_\-]?(?<d>\d{2})[_\-\sT]*(?<hh>\d{2})[_\-\.]?(?<mm>\d{2})[_\-\.]?(?<ss>\d{2})",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex GenericScreenshotTimePattern();

    private sealed record ScannedFileCandidate(
        FileInfo File,
        GalleryScannedImage Image,
        string Category,
        string Provider,
        string ExternalId,
        string Creator,
        string SourceUri,
        string GameId,
        string GameTitle,
        IReadOnlyList<string> Tags,
        string? GroupKey,
        string? GroupTitle,
        string Caption,
        DateTimeOffset? CapturedAt,
        string Stem,
        int? PageOrder
    );
}
