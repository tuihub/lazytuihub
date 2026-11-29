using System.Text.Json;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed record DetectionRules(
    DetectionRules.TraversalRules Traversal,
    DetectionRules.Filters Defaults,
    StoreManifest[] StoreManifests,
    DetectionRules.Engine[] Engines,
    DetectionHint[] Hints
)
{
    internal sealed record TraversalRules(string[] SkipDirectories);

    internal sealed record Filters(string[] IgnoreEntries, string[] GenericStems);

    internal sealed record Engine(
        string Id,
        string Name,
        EngineLayout[] Layouts,
        string[]? IgnoreEntries = null,
        string[]? GenericStems = null,
        string[]? StripStemSuffixes = null
    );

    private static readonly JsonSerializerOptions Options = new(JsonSerializerOptions.Web)
    {
        RespectRequiredConstructorParameters = true,
    };

    internal static DetectionRules Bundled { get; } = LoadBundled();

    private static DetectionRules LoadBundled()
    {
        using var input = GameDatasets.OpenDetectionRules();
        return Read(input);
    }

    internal static DetectionRules Read(Stream input) =>
        JsonSerializer.Deserialize<DetectionRules>(input, Options)
        ?? throw new JsonException("Empty game detection rules.");

    internal PlatformGame? Identify(
        SignatureDirectory directory,
        IReadOnlyDictionary<string, SteamLibraryCatalog> catalogs
    )
    {
        var engine = Engines
            .SelectMany(e => e.Layouts.Select(layout => layout.Match(directory, e, Defaults)))
            .FirstOrDefault(game => game is not null);
        var store = StoreManifests
            .Select(manifest =>
                manifest.Kind switch
                {
                    "gog-galaxy-info" => manifest.ReadGog(directory),
                    "steam-acf" => catalogs[manifest.Id].Identify(directory, engine?.Installation, this),
                    _ => null,
                }
            )
            .FirstOrDefault(game => game is not null);
        var game = store ?? engine;
        if (game?.Installation is not { } evidence)
            return null;
        if (store is not null && engine?.Installation is { } detected)
            evidence = evidence with
            {
                Engine = detected.Engine,
                Rule = detected.Rule,
                Signals = evidence.Signals.Concat(detected.Signals).Distinct(StringComparer.Ordinal).ToArray(),
                Entries = evidence.Entries.Length > 0 ? evidence.Entries : detected.Entries,
            };
        var hints = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var hint in Hints)
            if (
                !string.Equals(hint.Provider, evidence.Store, StringComparison.Ordinal)
                && !hints.ContainsKey(hint.Provider)
                && hint.Read(directory) is { } value
            )
                hints.Add(hint.Provider, value);
        return game with { Installation = evidence with { Hints = hints.Count == 0 ? null : hints } };
    }
}
