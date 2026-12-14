using System.Globalization;
using System.Text.RegularExpressions;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed partial class AudioWorkScanner(
    IAudioFileInspector inspector,
    IEnumerable<IAudioWorkProbe> probes,
    string scannerId,
    string displayName,
    string description
) : IAudioScanner
{
    internal const string DiscoverScanner = "discover";
    internal const string FoldersScanner = "folders";
    internal const string DefaultVariantKey = "default";
    internal const string DefaultCategory = "Audio";

    private const string VariantNoSeKey = "no-se";
    private const string VariantWithSeKey = "with-se";
    private const string VariantInstKey = "inst";
    private const string VariantHiResKey = "hi-res";
    private const string VariantLosslessKey = "lossless";
    private const string VariantBinauralKey = "binaural";

    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".flac",
        ".wav",
        ".mp3",
        ".ogg",
        ".opus",
        ".m4a",
        ".aac",
    };

    private static readonly HashSet<string> ScriptExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".lrc",
        ".vtt",
        ".srt",
    };

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp",
    };

    private static readonly HashSet<string> CoverStemNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "cover",
        "folder",
        "jacket",
        "front",
        "album",
    };

    private static readonly HashSet<string> SkippedDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "$RECYCLE.BIN",
        "System Volume Information",
        "@eaDir",
    };

    private static readonly (string Token, string VariantKey)[] VariantPatterns =
    [
        (VariantNoSeKey, VariantNoSeKey),
        ("nose", VariantNoSeKey),
        ("no se", VariantNoSeKey),
        ("no_se", VariantNoSeKey),
        ("seなし", VariantNoSeKey),
        ("se無し", VariantNoSeKey),
        ("无se", VariantNoSeKey),
        ("无音效", VariantNoSeKey),
        ("seあり", VariantWithSeKey),
        (VariantWithSeKey, VariantWithSeKey),
        ("with se", VariantWithSeKey),
        ("有se", VariantWithSeKey),
        ("off-vocal", VariantInstKey),
        ("off vocal", VariantInstKey),
        ("instrumental", VariantInstKey),
        (VariantInstKey, VariantInstKey),
        (VariantBinauralKey, VariantBinauralKey),
        (VariantHiResKey, VariantHiResKey),
        ("hires", VariantHiResKey),
        (VariantLosslessKey, VariantLosslessKey),
        ("flac", "flac"),
        ("wav", "wav"),
        ("mp3", "mp3"),
        ("opus", "opus"),
        ("ogg", "ogg"),
        ("aac", "aac"),
        ("m4a", "m4a"),
    ];

    private static readonly (string Token, string Label)[] VariantLabelTokens =
    [
        (VariantLosslessKey, "Lossless"),
        (VariantBinauralKey, "Binaural"),
        (DefaultVariantKey, "Default"),
        (VariantWithSeKey, "With SE"),
        (VariantHiResKey, "Hi-Res"),
        (VariantNoSeKey, "No-SE"),
        ("flac", "FLAC"),
        ("opus", "Opus"),
        (VariantInstKey, "Instrumental"),
        ("wav", "WAV"),
        ("mp3", "MP3"),
        ("ogg", "OGG"),
        ("aac", "AAC"),
        ("m4a", "M4A"),
    ];

    private readonly IAudioWorkProbe[] orderedProbes = probes.OrderBy(p => p.Order).ToArray();

    public string Id => scannerId;
    public string DisplayName => displayName;
    public string Description => description;

    public static AudioWorkScanner CreateDiscover(IAudioFileInspector inspector, IEnumerable<IAudioWorkProbe> probes) =>
        new(
            inspector,
            probes,
            DiscoverScanner,
            "Discover audio works",
            "Folds multi-disc and nested format/edition subfolders (WAV/No-SE) into unified works, parses CUE sheets, runs active probes, and links scripts."
        );

    public static AudioWorkScanner CreateFolders(IAudioFileInspector inspector, IEnumerable<IAudioWorkProbe> probes) =>
        new(
            inspector,
            probes,
            FoldersScanner,
            "Immediate work folders",
            "Treats each immediate subfolder as one audio work."
        );

    public static string VariantLabel(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return "Default";

        var remaining = key.Trim().ToLowerInvariant();
        var labels = new List<string>();
        while (remaining.Length > 0)
        {
            if (TryConsumeVariantToken(ref remaining, out var label))
            {
                labels.Add(label);
                continue;
            }
            var dash = remaining.IndexOf('-', StringComparison.Ordinal);
            if (dash < 0)
            {
                labels.Add(remaining.ToUpperInvariant());
                break;
            }
            labels.Add(remaining[..dash].ToUpperInvariant());
            remaining = remaining[(dash + 1)..];
        }
        return labels.Count > 0 ? string.Join(" · ", labels) : key.ToUpperInvariant();
    }

    public AudioScanBatch Scan(string rootPath, CancellationToken token)
    {
        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
        if (!Directory.Exists(fullRoot))
            throw new DirectoryNotFoundException($"Directory '{fullRoot}' does not exist.");

        var (directories, unreadable) = CollectDirectories(fullRoot, token);
        var workGroups = GroupIntoWorks(Id, fullRoot, directories);
        var scannedWorks = new List<ScannedAudioWork>(workGroups.Count);
        foreach (var (workRoot, dirs) in workGroups.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();
            if (BuildWork(fullRoot, workRoot, dirs, token) is { } built)
                scannedWorks.Add(built);
        }

        return new AudioScanBatch(fullRoot, Id, scannedWorks, unreadable);
    }

    private static bool TryConsumeVariantToken(ref string remaining, out string label)
    {
        foreach (var (token, display) in VariantLabelTokens)
        {
            if (string.Equals(remaining, token, StringComparison.Ordinal))
            {
                remaining = string.Empty;
                label = display;
                return true;
            }
            if (remaining.StartsWith(token + "-", StringComparison.Ordinal))
            {
                remaining = remaining[(token.Length + 1)..];
                label = display;
                return true;
            }
        }
        label = string.Empty;
        return false;
    }

    private static (Dictionary<string, DirectoryFiles> Directories, List<string> Unreadable) CollectDirectories(
        string fullRoot,
        CancellationToken token
    )
    {
        var unreadable = new List<string>();
        var directories = new Dictionary<string, DirectoryFiles>(StringComparer.Ordinal);
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(fullRoot));

        while (pending.TryPop(out var directory))
        {
            token.ThrowIfCancellationRequested();
            InspectDirectory(directory, fullRoot, pending, directories, unreadable, token);
        }
        return (directories, unreadable);
    }

    private static void InspectDirectory(
        DirectoryInfo directory,
        string fullRoot,
        Stack<DirectoryInfo> pending,
        Dictionary<string, DirectoryFiles> directories,
        List<string> unreadable,
        CancellationToken token
    )
    {
        try
        {
            var bucket = new DirectoryFiles();
            foreach (var entry in directory.EnumerateFileSystemInfos())
            {
                token.ThrowIfCancellationRequested();
                if ((entry.Attributes & FileAttributes.ReparsePoint) != FileAttributes.None)
                    continue;

                if (
                    entry is DirectoryInfo childDir
                    && !childDir.Name.StartsWith('.')
                    && !SkippedDirectories.Contains(childDir.Name)
                )
                    pending.Push(childDir);
                else if (entry is FileInfo file)
                    ClassifyFile(file, bucket);
            }

            if (bucket.HasAnyFiles)
                directories[directory.FullName] = bucket;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (string.Equals(directory.FullName, fullRoot, StringComparison.Ordinal))
                throw;
            unreadable.Add(directory.FullName);
        }
    }

    private static Dictionary<string, List<(string DirPath, DirectoryFiles Files)>> GroupIntoWorks(
        string scanner,
        string fullRoot,
        Dictionary<string, DirectoryFiles> directories
    )
    {
        var workRoots = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (dirPath, files) in directories)
        {
            if (files.AudioFiles.Count > 0 || files.CueFiles.Count > 0)
                workRoots.Add(ResolveWorkRoot(scanner, fullRoot, dirPath));
        }

        var grouped = workRoots.ToDictionary(
            root => root,
            _ => new List<(string, DirectoryFiles)>(),
            StringComparer.Ordinal
        );
        foreach (var (dirPath, files) in directories)
        {
            if (FindOwningWorkRoot(dirPath, workRoots) is { } owner)
                grouped[owner].Add((dirPath, files));
        }
        return grouped;
    }

    private static string ResolveWorkRoot(string scanner, string scanRoot, string audioDir)
    {
        if (string.Equals(audioDir, scanRoot, StringComparison.Ordinal))
            return scanRoot;

        if (string.Equals(scanner, FoldersScanner, StringComparison.Ordinal))
        {
            var rel = Path.GetRelativePath(scanRoot, audioDir);
            var firstSegment = rel.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries
            )[0];
            return Path.Combine(scanRoot, firstSegment);
        }

        var current = audioDir;
        while (!string.Equals(current, scanRoot, StringComparison.Ordinal))
        {
            var segment = Path.GetFileName(current);
            if (!IsDiscFolder(segment, out _) && MatchVariantFolder(segment) is null)
                break;
            var parent = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(parent))
                break;
            current = parent;
        }
        return current;
    }

    private static string? FindOwningWorkRoot(string dirPath, HashSet<string> workRoots)
    {
        var current = dirPath;
        while (!string.IsNullOrEmpty(current))
        {
            if (workRoots.Contains(current))
                return current;
            var parent = Path.GetDirectoryName(current);
            if (string.Equals(parent, current, StringComparison.Ordinal))
                break;
            current = parent;
        }
        return null;
    }

    private ScannedAudioWork? BuildWork(
        string scanRoot,
        string workRoot,
        List<(string DirPath, DirectoryFiles Files)> dirs,
        CancellationToken token
    )
    {
        var state = new WorkBuildState();
        foreach (var (dirPath, files) in dirs.OrderBy(item => item.DirPath, StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();
            var (variantKey, discHint) = ClassifyRelativeContext(workRoot, dirPath);
            var scriptByStem = BuildScriptLookup(files);
            var cueCoveredPaths = IndexCueTracks(dirPath, files, variantKey, discHint, state, token);
            IndexPhysicalTracks(files, cueCoveredPaths, scriptByStem, variantKey, discHint, state, token);
            IndexCompanionAttachments(files, scriptByStem, state);
            state.AudioFiles.AddRange(files.AudioFiles);
        }

        if (state.Tracks.Count == 0)
            return null;

        var hint = InspectWithProbes(scanRoot, workRoot, state.AudioFiles, state.Samples);
        return FinalizeWork(workRoot, state, hint);
    }

    private AudioWorkHint? InspectWithProbes(
        string scanRoot,
        string workRoot,
        List<FileInfo> audioFiles,
        List<InspectedAudioFile> samples
    )
    {
        AudioWorkHint? merged = null;
        foreach (var probe in orderedProbes)
            merged = MergeHints(merged, probe.Inspect(scanRoot, workRoot, audioFiles, samples));
        return merged;
    }

    private static AudioWorkHint? MergeHints(AudioWorkHint? primary, AudioWorkHint? fallback)
    {
        if (primary is null)
            return fallback;
        if (fallback is null)
            return primary;
        return new AudioWorkHint(
            Provider: primary.Provider ?? fallback.Provider,
            ExternalId: primary.ExternalId ?? fallback.ExternalId,
            Category: primary.Category ?? fallback.Category,
            Title: primary.Title ?? fallback.Title,
            AltTitle: primary.AltTitle ?? fallback.AltTitle,
            ReleaseCode: primary.ReleaseCode ?? fallback.ReleaseCode,
            Circle: primary.Circle ?? fallback.Circle,
            Composer: primary.Composer ?? fallback.Composer,
            ReleaseDate: primary.ReleaseDate ?? fallback.ReleaseDate,
            GameId: primary.GameId ?? fallback.GameId,
            GameTitle: primary.GameTitle ?? fallback.GameTitle,
            VoiceActors: MergeLists(primary.VoiceActors, fallback.VoiceActors),
            Tags: MergeLists(primary.Tags, fallback.Tags),
            SourceUri: primary.SourceUri ?? fallback.SourceUri
        );
    }

    private static IReadOnlyList<string>? MergeLists(IReadOnlyList<string>? first, IReadOnlyList<string>? second)
    {
        if (first is null or { Count: 0 })
            return second;
        if (second is null or { Count: 0 })
            return first;
        return first.Concat(second).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private HashSet<string> IndexCueTracks(
        string dirPath,
        DirectoryFiles files,
        string variantKey,
        int discHint,
        WorkBuildState state,
        CancellationToken token
    )
    {
        var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var cueFile in files.CueFiles.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            var parsedCue = CueSheetParser.ParseFile(cueFile.FullName);
            state.RecordAlbumAndArtist(parsedCue.AlbumTitle, parsedCue.AlbumPerformer);

            foreach (
                var fileGroup in parsedCue.Tracks.GroupBy(t => t.ReferencedFileName, StringComparer.OrdinalIgnoreCase)
            )
            {
                var backing = ResolveCueBackingFile(dirPath, fileGroup.Key, files.AudioFiles);
                if (backing is null)
                    continue;

                covered.Add(backing.FullName);
                var inspected = inspector.Inspect(backing, discHint, 1);
                state.RecordInspectedHints(inspected);

                foreach (var cueTrack in fileGroup.OrderBy(t => t.TrackNumber))
                {
                    var endMs = cueTrack.EndOffsetMs ?? inspected.DurationMs;
                    var durationMs = endMs > cueTrack.StartOffsetMs ? endMs - cueTrack.StartOffsetMs : 0L;
                    state.Tracks.Add(
                        new ScannedAudioTrack(
                            VariantKey: variantKey,
                            DiscNumber: discHint,
                            TrackNumber: cueTrack.TrackNumber,
                            Title: cueTrack.Title,
                            Artist: cueTrack.Performer,
                            Format: inspected.Format,
                            BitrateKbps: inspected.BitrateKbps,
                            SampleRateHz: inspected.SampleRateHz,
                            Lossless: inspected.Lossless,
                            DurationMs: durationMs,
                            IsCueVirtual: true,
                            StartOffsetMs: cueTrack.StartOffsetMs,
                            EndOffsetMs: endMs,
                            FilePath: backing.FullName,
                            MatchedScriptPath: null
                        )
                    );
                }
            }
        }
        return covered;
    }

    private void IndexPhysicalTracks(
        DirectoryFiles files,
        HashSet<string> cueCoveredPaths,
        Dictionary<string, FileInfo> scriptByStem,
        string variantKey,
        int discHint,
        WorkBuildState state,
        CancellationToken token
    )
    {
        var fallbackTrackNum = 1;
        foreach (var audioFile in files.AudioFiles.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            if (cueCoveredPaths.Contains(audioFile.FullName))
                continue;

            var inspected = inspector.Inspect(audioFile, discHint, fallbackTrackNum++);
            state.RecordAlbumAndArtist(inspected.Album, inspected.Artist);
            state.RecordInspectedHints(inspected);

            var stem = Path.GetFileNameWithoutExtension(audioFile.Name);
            var matchedScript = scriptByStem.GetValueOrDefault(stem);
            state.Tracks.Add(
                new ScannedAudioTrack(
                    VariantKey: variantKey,
                    DiscNumber: discHint > 1 ? discHint : inspected.DiscNumber,
                    TrackNumber: inspected.TrackNumber,
                    Title: inspected.Title,
                    Artist: inspected.Artist,
                    Format: inspected.Format,
                    BitrateKbps: inspected.BitrateKbps,
                    SampleRateHz: inspected.SampleRateHz,
                    Lossless: inspected.Lossless,
                    DurationMs: inspected.DurationMs,
                    IsCueVirtual: false,
                    StartOffsetMs: 0,
                    EndOffsetMs: inspected.DurationMs,
                    FilePath: audioFile.FullName,
                    MatchedScriptPath: matchedScript?.FullName
                )
            );
        }
    }

    private static void IndexCompanionAttachments(
        DirectoryFiles files,
        Dictionary<string, FileInfo> scriptByStem,
        WorkBuildState state
    )
    {
        foreach (var scriptFile in files.ScriptFiles)
            state.Attachments.Add(
                new(
                    "script",
                    scriptFile.Name,
                    scriptFile.Extension.TrimStart('.').ToLowerInvariant(),
                    scriptFile.Length,
                    scriptFile.FullName
                )
            );

        foreach (var textFile in files.TextFiles)
        {
            var stem = Path.GetFileNameWithoutExtension(textFile.Name);
            var isScript =
                scriptByStem.Values.Any(s => string.Equals(s.FullName, textFile.FullName, StringComparison.Ordinal))
                || LooksLikeScriptFilename(stem);
            state.Attachments.Add(
                new(isScript ? "script" : "booklet", textFile.Name, "txt", textFile.Length, textFile.FullName)
            );
        }

        foreach (var pdfFile in files.PdfFiles)
            state.Attachments.Add(new("booklet", pdfFile.Name, "pdf", pdfFile.Length, pdfFile.FullName));

        foreach (var imageFile in files.ImageFiles.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            var isCover = CoverStemNames.Contains(Path.GetFileNameWithoutExtension(imageFile.Name));
            if (isCover)
                state.ExplicitCover ??= imageFile.FullName;
            else
                state.FallbackImageCover ??= imageFile.FullName;
            state.Attachments.Add(
                new(
                    isCover ? "cover" : "image",
                    imageFile.Name,
                    imageFile.Extension.TrimStart('.').ToLowerInvariant(),
                    imageFile.Length,
                    imageFile.FullName
                )
            );
        }
    }

    private static ScannedAudioWork FinalizeWork(string workRoot, WorkBuildState state, AudioWorkHint? hint)
    {
        var folderName = Path.GetFileName(workRoot);
        if (string.IsNullOrWhiteSpace(folderName))
            folderName = workRoot;

        var parsedFolder = ParseWorkFolderName(folderName);
        var variantKeys = state.Tracks.Select(t => t.VariantKey).Distinct(StringComparer.Ordinal).ToArray();
        var preferredVariant = PickPreferredVariant(variantKeys, state.Tracks);
        var category = !string.IsNullOrWhiteSpace(hint?.Category) ? hint.Category.Trim() : DefaultCategory;
        var title = FirstNonEmpty(hint?.Title, parsedFolder.Title, state.AlbumTitles.FirstOrDefault(), folderName);
        var composer = FirstNonEmpty(hint?.Composer, state.ArtistNames.FirstOrDefault());
        var releaseCode = FirstNonEmpty(hint?.ReleaseCode, parsedFolder.ReleaseCode);
        var circle = FirstNonEmpty(hint?.Circle, parsedFolder.Circle);
        var releaseDate = FirstNonEmpty(hint?.ReleaseDate, state.ReleaseYear);
        var coverPath = state.ExplicitCover ?? state.FallbackImageCover ?? state.EmbeddedCover ?? string.Empty;

        var orderedTracks = state
            .Tracks.OrderBy(t => t.VariantKey, StringComparer.Ordinal)
            .ThenBy(t => t.DiscNumber)
            .ThenBy(t => t.TrackNumber)
            .ThenBy(t => t.StartOffsetMs)
            .ToArray();

        return new ScannedAudioWork(
            RootPath: workRoot,
            Category: category,
            Title: title,
            AltTitle: hint?.AltTitle ?? string.Empty,
            ReleaseCode: releaseCode,
            Circle: circle,
            Composer: composer,
            ReleaseDate: releaseDate,
            PreferredVariant: preferredVariant,
            CoverPath: coverPath,
            Provider: hint?.Provider ?? string.Empty,
            ExternalId: hint?.ExternalId ?? string.Empty,
            GameId: hint?.GameId ?? string.Empty,
            GameTitle: hint?.GameTitle ?? string.Empty,
            VoiceActors: hint?.VoiceActors ?? [],
            Tags: hint?.Tags ?? [],
            Tracks: orderedTracks,
            Attachments: state.Attachments
        );
    }

    private static string FirstNonEmpty(params string?[] candidates) =>
        candidates.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c))?.Trim() ?? string.Empty;

    private static Dictionary<string, FileInfo> BuildScriptLookup(DirectoryFiles files)
    {
        var map = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files.ScriptFiles.OrderBy(f => f.Extension, StringComparer.OrdinalIgnoreCase))
            map[Path.GetFileNameWithoutExtension(file.Name)] = file;
        foreach (var txt in files.TextFiles)
            map.TryAdd(Path.GetFileNameWithoutExtension(txt.Name), txt);
        return map;
    }

    private static FileInfo? ResolveCueBackingFile(
        string directory,
        string referencedFileName,
        List<FileInfo> audioFiles
    )
    {
        var direct = Path.Combine(directory, Path.GetFileName(referencedFileName));
        var exact = audioFiles.FirstOrDefault(f =>
            string.Equals(f.FullName, direct, StringComparison.OrdinalIgnoreCase)
        );
        if (exact is not null)
            return exact;

        var stem = Path.GetFileNameWithoutExtension(referencedFileName);
        var byStem = audioFiles.FirstOrDefault(f =>
            string.Equals(Path.GetFileNameWithoutExtension(f.Name), stem, StringComparison.OrdinalIgnoreCase)
        );
        return byStem ?? (audioFiles.Count == 1 ? audioFiles[0] : null);
    }

    private static (string VariantKey, int DiscNumber) ClassifyRelativeContext(string workRoot, string dirPath)
    {
        if (string.Equals(workRoot, dirPath, StringComparison.Ordinal))
            return (DefaultVariantKey, 1);

        var relative = Path.GetRelativePath(workRoot, dirPath);
        var segments = relative.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries
        );
        var variantParts = new List<string>();
        var disc = 1;

        foreach (var segment in segments)
        {
            if (IsDiscFolder(segment, out var parsedDisc))
                disc = parsedDisc;
            else if (
                MatchVariantFolder(segment) is { } matchedVariant
                && !variantParts.Contains(matchedVariant, StringComparer.Ordinal)
            )
                variantParts.Add(matchedVariant);
        }

        var composedKey = variantParts.Count > 0 ? string.Join("-", variantParts) : DefaultVariantKey;
        return (composedKey, disc);
    }

    private static bool IsDiscFolder(string name, out int discNumber)
    {
        var match = DiscFolderPattern().Match(name.Trim());
        if (
            match.Success
            && int.TryParse(match.Groups["num"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out discNumber)
        )
            return true;
        discNumber = 1;
        return false;
    }

    private static string? MatchVariantFolder(string name)
    {
        var lowered = name.Trim().ToLowerInvariant();
        foreach (var (token, key) in VariantPatterns)
        {
            if (
                string.Equals(lowered, token, StringComparison.Ordinal)
                || lowered.Contains(token, StringComparison.Ordinal)
            )
                return key;
        }
        return null;
    }

    private static string PickPreferredVariant(string[] variantKeys, List<ScannedAudioTrack> tracks)
    {
        if (variantKeys.Length == 1)
            return variantKeys[0];
        var losslessVariant = variantKeys.FirstOrDefault(key =>
            tracks.Any(t => string.Equals(t.VariantKey, key, StringComparison.Ordinal) && t.Lossless)
        );
        return losslessVariant ?? variantKeys[0];
    }

    private static (string ReleaseCode, string Circle, string Title) ParseWorkFolderName(string folderName)
    {
        var remaining = folderName.Trim();
        var releaseCode = string.Empty;
        var circle = string.Empty;

        if (CatalogCodePattern().Match(remaining) is { Success: true } catalogMatch)
        {
            releaseCode = catalogMatch.Value.ToUpperInvariant();
            remaining = remaining.Replace(catalogMatch.Value, " ", StringComparison.Ordinal).Trim();
        }

        var circleMatch = LeadingBracketPattern().Match(remaining);
        if (circleMatch.Success)
        {
            var candidate = circleMatch.Groups["inner"].Value.Trim();
            if (!AllDigitsOrDate(candidate))
            {
                circle = candidate;
                remaining = remaining[circleMatch.Length..].Trim();
            }
        }

        remaining = CleanupDelimitersPattern().Replace(remaining, " ").Trim(' ', '-', '_', '[', ']');
        return (releaseCode, circle, string.IsNullOrWhiteSpace(remaining) ? folderName.Trim() : remaining);
    }

    private static bool LooksLikeScriptFilename(string stem) =>
        stem.Contains("script", StringComparison.OrdinalIgnoreCase)
        || stem.Contains("台本", StringComparison.Ordinal)
        || stem.Contains("剧本", StringComparison.Ordinal)
        || stem.Contains("lyrics", StringComparison.OrdinalIgnoreCase)
        || stem.Contains("歌词", StringComparison.Ordinal);

    private static bool AllDigitsOrDate(string value) =>
        value.Length > 0 && value.All(ch => char.IsAsciiDigit(ch) || ch is '-' or '.' or '/');

    private static void ClassifyFile(FileInfo file, DirectoryFiles bucket)
    {
        var ext = file.Extension;
        if (AudioExtensions.Contains(ext))
            bucket.AudioFiles.Add(file);
        else if (string.Equals(ext, ".cue", StringComparison.OrdinalIgnoreCase))
            bucket.CueFiles.Add(file);
        else if (ScriptExtensions.Contains(ext))
            bucket.ScriptFiles.Add(file);
        else if (string.Equals(ext, ".txt", StringComparison.OrdinalIgnoreCase))
            bucket.TextFiles.Add(file);
        else if (string.Equals(ext, ".pdf", StringComparison.OrdinalIgnoreCase))
            bucket.PdfFiles.Add(file);
        else if (ImageExtensions.Contains(ext))
            bucket.ImageFiles.Add(file);
    }

    [GeneratedRegex(
        @"\A(?:disc|disk|cd)[\s._\-]*(?<num>\d{1,2})\z",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex DiscFolderPattern();

    [GeneratedRegex(@"\b[A-Z]{2,6}-\d{3,5}\b", RegexOptions.NonBacktracking)]
    private static partial Regex CatalogCodePattern();

    [GeneratedRegex(
        @"\A[\[\(【](?<inner>[^\]\)】]{1,64})[\]\)】]\s*",
        RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex LeadingBracketPattern();

    [GeneratedRegex(@"\s{2,}", RegexOptions.NonBacktracking)]
    private static partial Regex CleanupDelimitersPattern();

    private sealed class WorkBuildState
    {
        public List<ScannedAudioTrack> Tracks { get; } = [];
        public List<ScannedAudioAttachment> Attachments { get; } = [];
        public List<FileInfo> AudioFiles { get; } = [];
        public List<InspectedAudioFile> Samples { get; } = [];
        public List<string> AlbumTitles { get; } = [];
        public List<string> ArtistNames { get; } = [];
        public string? ExplicitCover { get; set; }
        public string? FallbackImageCover { get; set; }
        public string? EmbeddedCover { get; set; }
        public string ReleaseYear { get; set; } = string.Empty;

        public void RecordAlbumAndArtist(string album, string artist)
        {
            if (!string.IsNullOrWhiteSpace(album))
                AlbumTitles.Add(album);
            if (!string.IsNullOrWhiteSpace(artist))
                ArtistNames.Add(artist);
        }

        public void RecordInspectedHints(InspectedAudioFile inspected)
        {
            if (Samples.Count < 8)
                Samples.Add(inspected);
            EmbeddedCover ??= inspected.EmbeddedCoverPath;
            if (string.IsNullOrEmpty(ReleaseYear) && !string.IsNullOrEmpty(inspected.ReleaseYear))
                ReleaseYear = inspected.ReleaseYear;
        }
    }

    private sealed class DirectoryFiles
    {
        public List<FileInfo> AudioFiles { get; } = [];
        public List<FileInfo> CueFiles { get; } = [];
        public List<FileInfo> ScriptFiles { get; } = [];
        public List<FileInfo> TextFiles { get; } = [];
        public List<FileInfo> PdfFiles { get; } = [];
        public List<FileInfo> ImageFiles { get; } = [];
        public bool HasAnyFiles =>
            AudioFiles.Count > 0
            || CueFiles.Count > 0
            || ScriptFiles.Count > 0
            || TextFiles.Count > 0
            || PdfFiles.Count > 0
            || ImageFiles.Count > 0;
    }
}
