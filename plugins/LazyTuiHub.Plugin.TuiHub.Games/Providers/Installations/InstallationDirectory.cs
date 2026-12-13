using System.IO.Enumeration;

namespace LazyTuiHub.Plugin.TuiHub.Games;

// A probe only enumerates the immediate directory and subdirectories named by its rules.
public sealed class InstallationDirectory
{
    public static IReadOnlyList<string> DefaultSkippedDirectories { get; } =
    [".git", "__MACOSX", "_CommonRedist", "*.dSYM"];

    public static IReadOnlyList<string> DefaultIgnoredEntries { get; } =
    ["unins*.exe", "uninstall*.exe", "dxwebsetup.exe", "config.exe"];

    public static IReadOnlyList<string> DefaultGenericStems { get; } = ["game", "start", "play", "launcher", "index"];

    private readonly Dictionary<string, FileSystemInfo[]> listings = new(StringComparer.Ordinal);

    public InstallationDirectory(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = root;
    }

    public string Root { get; }

    public FileSystemInfo[] List(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!listings.TryGetValue(path, out var entries))
        {
            entries = new DirectoryInfo(path)
                .EnumerateFileSystemInfos()
                .Where(entry => !entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                .OrderBy(entry => entry.Name, StringComparer.Ordinal)
                .ToArray();
            listings.Add(path, entries);
        }
        return entries;
    }

    public IEnumerable<FileSystemInfo> Matches(string pattern, string? stem = null, string? project = null)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        IEnumerable<FileSystemInfo> entries = [new DirectoryInfo(Root)];
        foreach (var segment in pattern.TrimEnd('/').Split('/'))
        {
            var bound =
                (stem is not null && segment.Contains("{stem}", StringComparison.Ordinal))
                || (project is not null && segment.Contains("{project}", StringComparison.Ordinal));
            var name = stem is null ? segment : segment.Replace("{stem}", stem, StringComparison.Ordinal);
            if (project is not null)
                name = name.Replace("{project}", project, StringComparison.Ordinal);
            entries = entries
                .OfType<DirectoryInfo>()
                .SelectMany(directory =>
                    List(directory.FullName)
                        .Where(entry =>
                            bound
                                ? name.Equals(entry.Name, StringComparison.OrdinalIgnoreCase)
                                : MatchesName(segment, entry.Name)
                        )
                );
        }
        return pattern.EndsWith('/') ? entries.OfType<DirectoryInfo>() : entries.OfType<FileInfo>();
    }

    public FileSystemInfo? Resolve(string relative, bool directory)
    {
        ArgumentNullException.ThrowIfNull(relative);
        FileSystemInfo? current = new DirectoryInfo(Root);
        var parts = relative.Replace('\\', '/').Split('/');
        for (var i = 0; i < parts.Length; i++)
        {
            if (current is not DirectoryInfo parent || parts[i] is "" or "." or "..")
                return null;
            var wantDirectory = directory || i < parts.Length - 1;
            current = List(parent.FullName)
                .FirstOrDefault(child =>
                    (child is DirectoryInfo) == wantDirectory
                    && child.Name.Equals(parts[i], StringComparison.OrdinalIgnoreCase)
                );
        }
        return current;
    }

    public IEnumerable<FileInfo> EntryFiles(
        string pattern,
        IReadOnlyCollection<string> ignored,
        bool requireExtensionless = false,
        bool captureProject = false
    )
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(ignored);
        var resolvedPattern = captureProject ? pattern.Replace("{project}", "*", StringComparison.Ordinal) : pattern;
        return Matches(resolvedPattern)
            .OfType<FileInfo>()
            .Where(file =>
                !(requireExtensionless && file.Name.Contains('.', StringComparison.Ordinal))
                && !ignored.Any(ignore => MatchesName(ignore, file.Name))
            );
    }

    public static bool MatchesName(string pattern, string name)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(name);
        return FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: true);
    }

    public static bool IsSkippedSegment(string segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        return DefaultSkippedDirectories.Any(pattern => MatchesName(pattern, segment));
    }

    public static bool HasBytes(FileInfo file, ReadOnlySpan<byte> expected, long offset = 0)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (expected.IsEmpty)
            return true;
        using var input = file.OpenRead();
        if (offset > input.Length)
            return false;
        input.Position = offset;
        var prefix = new byte[expected.Length];
        return input.ReadAtLeast(prefix, prefix.Length, throwOnEndOfStream: false) == prefix.Length
            && prefix.AsSpan().SequenceEqual(expected);
    }

    public string Relative(FileSystemInfo file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Path.GetRelativePath(Root, file.FullName).Replace(Path.DirectorySeparatorChar, '/');
    }
}
