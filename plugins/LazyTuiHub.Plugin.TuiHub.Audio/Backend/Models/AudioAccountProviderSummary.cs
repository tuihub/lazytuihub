namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed record AudioAccountProviderSummary(
    string Id,
    string DisplayName,
    string SignInPage,
    bool UsesToken,
    string CredentialLabel
);
