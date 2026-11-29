using System.IO.Enumeration;
using System.Text.Json;

namespace LazyTuiHub.Plugin.TuiHub.Games;

// A probe only enumerates the immediate directory and subdirectories named by its rules.
internal sealed class SignatureDirectory(string root)
{
    private readonly Dictionary<string, FileSystemInfo[]> listings = new(StringComparer.Ordinal);
    public string Root => root;

    public FileSystemInfo[] List(string path)
    {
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
        IEnumerable<FileSystemInfo> entries = [new DirectoryInfo(root)];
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
        FileSystemInfo? current = new DirectoryInfo(root);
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

    public static string EntryPath(JsonElement entry) =>
        entry.ValueKind == JsonValueKind.String ? entry.GetString()! : entry.GetProperty("path").GetString()!;

    public IEnumerable<FileInfo> EntryFiles(JsonElement entry, IEnumerable<string> ignored, bool captureProject = false)
    {
        var pattern = EntryPath(entry);
        if (captureProject)
            pattern = pattern.Replace("{project}", "*", StringComparison.Ordinal);
        var noExtension =
            entry.ValueKind == JsonValueKind.Object && entry.GetProperty("extension").GetString() is "none";
        return Matches(pattern)
            .OfType<FileInfo>()
            .Where(file =>
                !(noExtension && file.Name.Contains('.', StringComparison.Ordinal))
                && !ignored.Any(ignore => MatchesName(ignore, file.Name))
            );
    }

    public static bool MatchesName(string pattern, string name) =>
        FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: true);

    public string Relative(FileSystemInfo file) =>
        Path.GetRelativePath(root, file.FullName).Replace(Path.DirectorySeparatorChar, '/');
}
