namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public abstract class GalleryAccountProvider
{
    public abstract string Id { get; }
    public abstract string DisplayName { get; }
    public abstract Uri SignInPage { get; }
    public virtual bool UsesToken => true;
    public virtual string CredentialLabel => "API token";

    public abstract Task<PlatformGalleryIdentity> IdentifyAsync(
        HttpClient client,
        string secret,
        CancellationToken token
    );

    public abstract Task<IReadOnlyList<PlatformGalleryItem>> LibraryAsync(
        HttpClient client,
        string externalAccountId,
        string secret,
        CancellationToken token
    );
}
