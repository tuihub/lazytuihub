using System.Globalization;
using LazyTuiHub.Plugin.TuiHub.Games;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

internal sealed class SteamStoreProbe : IStoreInstallationProbe
{
    private const string ProviderId = "steam";
    private const string AppsDirectory = "common";
    private const string ManifestPattern = "appmanifest_*.acf";
    private const string SpacewarAppId = "480";

    private static readonly string[] SkipDirectories = ["downloading", "shadercache", "temp", "workshop", "compatdata"];

    private static readonly HashSet<string> IgnoredAppIds = new(StringComparer.Ordinal)
    {
        "228980",
        "1070560",
        "1391110",
        "1628350",
        "1493710",
    };

    private static readonly string[] IgnoredEntries =
    [
        .. InstallationDirectory.DefaultIgnoredEntries,
        "UnityCrashHandler*",
        "CrashReportClient*",
        "UE*PrereqSetup*.exe",
        "vc_redist*.exe",
        "vcredist*.exe",
        "dxsetup.exe",
    ];

    private static readonly string[] FallbackEntryTiers =
    [
        "*.exe",
        "*.x86_64",
        "*.x86",
        "*.sh",
        "*.app/Contents/MacOS/*",
        "Contents/MacOS/*",
        "*/*.exe",
        "*/*.x86_64",
        "*/*.x86",
        "*/*.sh",
        "*/*/*.exe",
        "*/*/*.x86_64",
    ];

    private static readonly string[] HintPaths = ["steam_appid.txt", "*/Binaries/*/steam_appid.txt"];

    public string Provider => ProviderId;

    public IStoreScanSession BeginScan() => new Session();

    private sealed class Session : IStoreScanSession
    {
        private sealed record Receipt(string Id, string Title, FileInfo File);

        private static readonly StringComparer Paths = OperatingSystem.IsWindows()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        private readonly Dictionary<string, Receipt> records = new(Paths);
        private readonly HashSet<string> skipped = new(Paths);

        public string Provider => ProviderId;

        public bool MayContainLibraryChild(string childDirectoryName) =>
            childDirectoryName.Equals(AppsDirectory, StringComparison.OrdinalIgnoreCase)
            || IsSkipDirectory(childDirectoryName);

        public bool Claims(string fullPath) => records.ContainsKey(fullPath);

        public bool ShouldSkip(string fullPath) => skipped.Contains(fullPath);

        public void IndexLibrary(InstallationDirectory directory, CancellationToken token)
        {
            var files = directory.Matches(ManifestPattern).OfType<FileInfo>().ToArray();
            if (files.Length == 0)
                return;
            foreach (
                var child in directory.List(directory.Root).OfType<DirectoryInfo>().Where(d => IsSkipDirectory(d.Name))
            )
                skipped.Add(child.FullName);

            var targets = new Dictionary<string, Receipt?>(Paths);
            var ignored = new HashSet<string>(Paths);
            foreach (var file in files)
            {
                token.ThrowIfCancellationRequested();
                ReadReceipt(directory, file, targets, ignored);
            }
            foreach (var (target, receipt) in targets.Where(pair => pair.Value is not null))
                records[target] = receipt!;
            ignored.ExceptWith(targets.Keys);
            skipped.UnionWith(ignored);
        }

        public PlatformGame? Identify(InstallationDirectory directory, InstallationEvidence? detectedEngine)
        {
            if (!records.TryGetValue(directory.Root, out var receipt))
                return null;
            var entries = detectedEngine?.Entries ?? FallbackEntries(directory);
            if (entries.Length == 0)
                return null;
            var source = directory.Relative(receipt.File);
            return new(
                receipt.Id,
                receipt.Title,
                "Installed",
                directory.Root,
                Installation: new(ProviderId, null, [source], entries, source)
            );
        }

        public string? ReadHint(InstallationDirectory directory)
        {
            foreach (var file in HintPaths.SelectMany(pattern => directory.Matches(pattern)).OfType<FileInfo>())
            {
                var value = File.ReadLines(file.FullName).FirstOrDefault();
                if (!uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id == 0)
                    continue;
                var text = id.ToString(CultureInfo.InvariantCulture);
                if (!string.Equals(text, SpacewarAppId, StringComparison.Ordinal))
                    return text;
            }
            return null;
        }

        private static void ReadReceipt(
            InstallationDirectory directory,
            FileInfo file,
            Dictionary<string, Receipt?> targets,
            HashSet<string> ignored
        )
        {
            var fields = SteamAppState.Read(file.FullName);
            var id = fields?.GetValueOrDefault("appid");
            var folder = fields?.GetValueOrDefault("installdir");
            if (
                string.IsNullOrEmpty(id)
                || id[0] == '0'
                || !id.All(char.IsAsciiDigit)
                || !uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out _)
                || !file.Name.Equals($"appmanifest_{id}.acf", StringComparison.OrdinalIgnoreCase)
                || !SteamAppState.IsSafeInstallDirectoryName(folder)
                || directory.Resolve(AppsDirectory + "/" + folder, directory: true) is not DirectoryInfo target
            )
                return;
            if (IgnoredAppIds.Contains(id))
                ignored.Add(target.FullName);
            else if (
                fields!.GetValueOrDefault("name")?.Trim() is { Length: > 0 } title
                && !targets.TryAdd(target.FullName, new(id, title, file))
            )
                targets[target.FullName] = null;
        }

        private static string[] FallbackEntries(InstallationDirectory directory)
        {
            foreach (var tier in FallbackEntryTiers)
            {
                var entries = directory
                    .EntryFiles(tier, IgnoredEntries)
                    .Select(directory.Relative)
                    .Where(path => !path.Split('/').SkipLast(1).Any(InstallationDirectory.IsSkippedSegment))
                    .ToArray();
                if (entries.Length > 0)
                    return entries;
            }
            return [];
        }

        private static bool IsSkipDirectory(string name) =>
            SkipDirectories.Any(pattern => InstallationDirectory.MatchesName(pattern, name));
    }
}
