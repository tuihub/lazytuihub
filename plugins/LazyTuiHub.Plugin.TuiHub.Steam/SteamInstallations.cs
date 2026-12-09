using System.Globalization;
using LazyTuiHub.Plugin.TuiHub.Games;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

internal sealed class SteamInstallations : IInstallationScanner
{
    public string Id => "steam";
    public string Name => "Steam library";
    public string Description => "Read installed games from a Steam library or its steamapps folder.";

    private const string AppsDirectory = "steamapps";

    public InstallationScan Scan(string root, CancellationToken token)
    {
        var apps = Path.GetFileName(root).Equals(AppsDirectory, StringComparison.OrdinalIgnoreCase)
            ? root
            : Path.Combine(root, AppsDirectory);
        var libraries = new HashSet<string>(
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal
        )
        {
            apps,
        };
        foreach (var folders in Directory.EnumerateFiles(apps, "libraryfolders.vdf"))
        {
            foreach (var value in SteamAppState.ReadLibraryPaths(folders))
                libraries.Add(Path.GetFullPath(Path.Combine(value, AppsDirectory)));
        }

        var games = new List<PlatformGame>();
        var unreadable = new List<ScanGap>();
        foreach (var library in libraries)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                foreach (var manifest in Directory.EnumerateFiles(library, "appmanifest_*.acf"))
                {
                    token.ThrowIfCancellationRequested();
                    ReadManifest(library, manifest, games, unreadable);
                }
            }
            catch (Exception error)
                when (!libraries.Comparer.Equals(library, apps) && error is IOException or UnauthorizedAccessException)
            {
                unreadable.Add(new(library));
            }
        }
        return new(games, unreadable);
    }

    private static void ReadManifest(
        string library,
        string manifest,
        List<PlatformGame> games,
        List<ScanGap> unreadable
    )
    {
        var id = Path.GetFileNameWithoutExtension(manifest)["appmanifest_".Length..];
        var externalId = id.Length > 0 && id.All(char.IsAsciiDigit) ? id : null;
        try
        {
            var fields = SteamAppState.Read(manifest);
            if (
                fields is null
                || externalId is null
                || !id.Equals(fields.GetValueOrDefault("appid"), StringComparison.Ordinal)
                || !int.TryParse(fields.GetValueOrDefault("StateFlags"), CultureInfo.InvariantCulture, out var flags)
            )
            {
                unreadable.Add(new(library, externalId, manifest));
                return;
            }
            const int fullyInstalled = 4;
            if ((flags & fullyInstalled) == 0)
                return;

            var name = fields.GetValueOrDefault("name");
            var folder = fields.GetValueOrDefault("installdir");
            if (
                string.IsNullOrWhiteSpace(name)
                || string.IsNullOrWhiteSpace(folder)
                || folder is "." or ".."
                || folder.IndexOfAny(['/', '\\']) >= 0
            )
            {
                unreadable.Add(new(library, id, manifest));
                return;
            }
            var path = Path.Combine(library, "common", folder);
            if (InstalledDirectoryExists(path))
                games.Add(
                    new(id, name, "Installed", path, Installation: new("steam", null, [Path.GetFileName(manifest)], []))
                );
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            unreadable.Add(new(library, externalId, manifest));
        }
    }

    private static bool InstalledDirectoryExists(string path)
    {
        try
        {
            return File.GetAttributes(path).HasFlag(FileAttributes.Directory);
        }
        catch (Exception error) when (error is DirectoryNotFoundException or FileNotFoundException)
        {
            return false;
        }
    }
}
