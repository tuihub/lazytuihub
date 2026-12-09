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
        var folders = Path.Combine(apps, "libraryfolders.vdf");
        if (File.Exists(folders))
            foreach (var value in SteamAppState.ReadLibraryPaths(folders))
                libraries.Add(Path.Combine(value, AppsDirectory));
        var result = new List<PlatformGame>();
        foreach (var library in libraries)
            result.AddRange(ReadInstalled(library, token));
        return new(result, []);
    }

    private static List<PlatformGame> ReadInstalled(string directory, CancellationToken token)
    {
        var result = new List<PlatformGame>();
        if (!Directory.Exists(directory))
            return result;
        foreach (var manifest in Directory.EnumerateFiles(directory, "appmanifest_*.acf"))
        {
            token.ThrowIfCancellationRequested();
            var fields = SteamAppState.Read(manifest);
            if (
                fields is null
                || !fields.TryGetValue("appid", out var id)
                || !fields.TryGetValue("name", out var name)
                || !fields.TryGetValue("installdir", out var folder)
                || !int.TryParse(fields.GetValueOrDefault("StateFlags"), CultureInfo.InvariantCulture, out var flags)
            )
                continue;
            const int fullyInstalled = 4;
            if (
                (flags & fullyInstalled) == 0
                || !string.Equals(folder, Path.GetFileName(folder), StringComparison.Ordinal)
                || folder is "." or ".."
            )
                continue;
            var path = Path.Combine(directory, "common", folder);
            if (InstalledDirectoryExists(path))
                result.Add(
                    new(id, name, "Installed", path, Installation: new("steam", null, [Path.GetFileName(manifest)], []))
                );
        }
        return result;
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
