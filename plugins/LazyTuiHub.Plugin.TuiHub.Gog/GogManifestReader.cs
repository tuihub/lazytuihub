using System.Text.Json;

namespace LazyTuiHub.Plugin.TuiHub.Gog;

internal static class GogManifestReader
{
    private const int MaxParentHops = 4;

    internal static GogLocalReceipt? FindNearestReceipt(string startDirectory, string scanRoot)
    {
        var current = new DirectoryInfo(startDirectory);
        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(scanRoot));

        for (var depth = 0; depth <= MaxParentHops && current is not null; depth++)
        {
            var receipt = ReadFromDirectory(current);
            if (receipt is not null)
                return receipt;
            if (string.Equals(current.FullName, fullRoot, StringComparison.OrdinalIgnoreCase))
                break;
            current = current.Parent;
        }
        return null;
    }

    private static GogLocalReceipt? ReadFromDirectory(DirectoryInfo directory)
    {
        try
        {
            foreach (var file in directory.EnumerateFiles("goggame-*.info"))
            {
                if (TryParseReceipt(file) is { } receipt)
                    return receipt;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        return null;
    }

    private static GogLocalReceipt? TryParseReceipt(FileInfo file)
    {
        try
        {
            using var stream = file.OpenRead();
            using var doc = JsonDocument.Parse(stream);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return null;
            var root = doc.RootElement;
            var gameId = ReadField(root, "gameId");
            var name = ReadField(root, "name");
            if (string.IsNullOrWhiteSpace(gameId) || !gameId.All(char.IsAsciiDigit) || string.IsNullOrWhiteSpace(name))
                return null;
            return new GogLocalReceipt(gameId, name.Trim());
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static string? ReadField(JsonElement obj, string key) =>
        obj.TryGetProperty(key, out var prop) && prop.ValueKind == JsonValueKind.String ? prop.GetString() : null;

    internal sealed record GogLocalReceipt(string GameId, string Name);
}
