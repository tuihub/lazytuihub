namespace LazyTuiHub.Plugin.TuiHub.Audio;

public abstract class AudioAccountProvider
{
    public abstract string Id { get; }
    public abstract string DisplayName { get; }
    public abstract Uri SignInPage { get; }
    public virtual bool UsesToken => true;
    public virtual string CredentialLabel => "Access token";

    public abstract Task<PlatformAudioIdentity> IdentifyAsync(
        HttpClient client,
        string secret,
        CancellationToken token
    );

    public abstract Task<IReadOnlyList<PlatformAudioWork>> LibraryAsync(
        HttpClient client,
        string externalAccountId,
        string secret,
        CancellationToken token
    );
}
