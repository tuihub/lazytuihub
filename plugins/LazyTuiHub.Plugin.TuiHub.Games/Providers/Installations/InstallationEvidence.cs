namespace LazyTuiHub.Plugin.TuiHub.Games;

public sealed record InstallationEvidence(
    string? Store,
    string? Engine,
    string[] Signals,
    string[] Entries,
    string? TitleFile = null,
    string? Rule = null,
    IReadOnlyDictionary<string, string>? Hints = null
);
