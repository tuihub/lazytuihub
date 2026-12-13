using System.Text.Json;
using LazyTuiHub.Plugin.TuiHub.Games;

namespace LazyTuiHub.Plugin.TuiHub.Gog;

internal sealed class GogStoreProbe : IStoreInstallationProbe, IStoreScanSession
{
    private const string ProviderId = "gog";
    private const string ReceiptPattern = "goggame-*.info";

    public string Provider => ProviderId;

    public IStoreScanSession BeginScan() => this;

    public bool MayContainLibraryChild(string childDirectoryName) => false;

    public void IndexLibrary(InstallationDirectory directory, CancellationToken token)
    {
        // GOG receipts live directly inside each installation root.
    }

    public bool Claims(string fullPath) => false;

    public bool ShouldSkip(string fullPath) => false;

    public string? ReadHint(InstallationDirectory directory) => null;

    public PlatformGame? Identify(InstallationDirectory directory, InstallationEvidence? detectedEngine)
    {
        PlatformGame? result = null;
        foreach (var file in directory.Matches(ReceiptPattern).OfType<FileInfo>())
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

    private static PlatformGame? ReadGame(InstallationDirectory directory, FileInfo file)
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
                Installation: new(ProviderId, null, [file.Name], entries, file.Name)
            );
        }
    }

    private static IEnumerable<string> PrimaryEntries(InstallationDirectory directory, JsonElement root)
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
