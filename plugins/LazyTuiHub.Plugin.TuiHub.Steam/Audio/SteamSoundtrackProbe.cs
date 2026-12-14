using System.Text.RegularExpressions;
using LazyTuiHub.Plugin.TuiHub.Audio;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

internal sealed partial class SteamSoundtrackProbe(IServiceProvider services, IPluginAvailability? availability = null)
    : IAudioWorkProbe
{
    private const string ProviderId = "steam";
    private const string SoundtrackCategory = "Soundtrack";
    private const int ProbeOrder = 25;

    public int Order => ProbeOrder;

    public AudioWorkHint? Inspect(
        string scanRoot,
        string workRoot,
        IReadOnlyList<FileInfo> audioFiles,
        IReadOnlyList<InspectedAudioFile> samples
    )
    {
        var workDir = new DirectoryInfo(workRoot);
        var musicParent = workDir.Parent;
        if (musicParent is null)
            return null;

        var isSteamMusic =
            string.Equals(musicParent.Name, "music", StringComparison.OrdinalIgnoreCase)
            && string.Equals(musicParent.Parent?.Name, "steamapps", StringComparison.OrdinalIgnoreCase);
        if (!isSteamMusic)
            return null;

        var steamappsDir = musicParent.Parent!;
        var matched = FindMatchingAppManifest(steamappsDir, workDir.Name);
        var linked = matched.AppId is not null
            ? SteamGamesBinding.TryResolveLinkedGame(services, availability, matched.AppId)
            : null;

        return new AudioWorkHint(
            Provider: ProviderId,
            ExternalId: matched.AppId,
            Category: SoundtrackCategory,
            Title: matched.Name,
            GameId: linked?.GameId,
            GameTitle: linked?.GameTitle
        );
    }

    private static (string? AppId, string? Name) FindMatchingAppManifest(DirectoryInfo steamappsDir, string folderName)
    {
        try
        {
            foreach (var acf in steamappsDir.EnumerateFiles("appmanifest_*.acf"))
            {
                var content = File.ReadAllText(acf.FullName);
                var installDir = ExtractQuotedField(content, "installdir");
                if (!string.Equals(installDir, folderName, StringComparison.OrdinalIgnoreCase))
                    continue;
                var appId = ExtractQuotedField(content, "appid");
                var name = ExtractQuotedField(content, "name");
                if (!string.IsNullOrWhiteSpace(appId))
                    return (appId, name);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return (null, null);
        }
        return (null, null);
    }

    private static string? ExtractQuotedField(string content, string field)
    {
        var match = AcfPairPattern().Match(content);
        while (match.Success)
        {
            if (string.Equals(match.Groups["key"].Value, field, StringComparison.OrdinalIgnoreCase))
                return match.Groups["val"].Value;
            match = match.NextMatch();
        }
        return null;
    }

    [GeneratedRegex(
        @"""(?<key>[a-zA-Z0-9_]+)""\s+""(?<val>[^""]*)""",
        RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking
    )]
    private static partial Regex AcfPairPattern();
}
