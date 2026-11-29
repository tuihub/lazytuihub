using System.Text.Json;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed record StoreManifest(
    string Id,
    string Store,
    string Kind,
    string? Path = null,
    string? AppsDir = null,
    string[]? SkipDirectories = null,
    string[]? Ignore = null,
    string[]? IgnoreEntries = null,
    JsonElement[]? Entries = null
)
{
    public PlatformGame? ReadGog(SignatureDirectory directory)
    {
        if (Path is null)
            return null;
        PlatformGame? result = null;
        foreach (var file in directory.Matches(Path).OfType<FileInfo>())
        {
            var game = ReadGame(directory, file);
            if (game is null)
                continue;
            if (result is not null)
                return null;
            result = game;
        }
        return result;
    }

    private PlatformGame? ReadGame(SignatureDirectory directory, FileInfo file)
    {
        using var stream = file.OpenRead();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(stream);
        }
        catch (JsonException)
        {
            return null;
        }
        using (document)
        {
            var root = document.RootElement;
            var id = Field(root, "gameId");
            var title = Field(root, "name");
            if (
                string.IsNullOrWhiteSpace(id)
                || !id.All(char.IsAsciiDigit)
                || string.IsNullOrWhiteSpace(title)
                || !file.Name.Equals($"goggame-{id}.info", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(id, Field(root, "rootGameId"), StringComparison.Ordinal)
            )
                return null;
            var entries = PrimaryEntries(directory, root).ToArray();
            if (entries.Length == 0)
                return null;
            return new(
                id,
                title,
                "Installed",
                directory.Root,
                Installation: new(Store, null, [file.Name], entries, file.Name)
            );
        }
    }

    private static IEnumerable<string> PrimaryEntries(SignatureDirectory directory, JsonElement root)
    {
        if (!root.TryGetProperty("playTasks", out var tasks) || tasks.ValueKind != JsonValueKind.Array)
            yield break;
        foreach (var task in tasks.EnumerateArray())
        {
            var path = Field(task, "path")?.Replace('\\', '/');
            if (
                path is null
                || !task.TryGetProperty("isPrimary", out var primary)
                || primary.ValueKind != JsonValueKind.True
                || !string.Equals(Field(task, "type"), "FileTask", StringComparison.OrdinalIgnoreCase)
            )
                continue;
            if (directory.Resolve(path, directory: false) is FileInfo entry)
                yield return directory.Relative(entry);
        }
    }

    private static string? Field(JsonElement obj, string key) =>
        obj.ValueKind == JsonValueKind.Object
        && obj.TryGetProperty(key, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
