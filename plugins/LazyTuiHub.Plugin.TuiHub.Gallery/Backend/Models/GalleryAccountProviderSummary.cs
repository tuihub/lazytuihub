namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed record GalleryAccountProviderSummary(
    string Id,
    string DisplayName,
    string SignInPage,
    bool UsesToken,
    string CredentialLabel
);
