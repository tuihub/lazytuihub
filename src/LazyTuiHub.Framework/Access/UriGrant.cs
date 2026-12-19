namespace LazyTuiHub.Framework;

public sealed record UriGrant
{
    public string Uri { get; }
    public AccessMode Allow { get; }
    public AccessMode Deny { get; }
    public AccessMode Mode => Allow & ~Deny;

    public UriGrant(string uri, AccessMode allow, AccessMode deny = AccessMode.None)
    {
        Uri = ResourceUri.Canonical(uri);
        Allow = allow;
        Deny = deny;
    }
}
