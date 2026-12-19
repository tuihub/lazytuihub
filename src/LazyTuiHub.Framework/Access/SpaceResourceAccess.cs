namespace LazyTuiHub.Framework;

public sealed record SpaceResourceAccess(string Plugin, string Collection, AccessMode Mode)
{
    public string UriFor(string space) => ResourceUri.InSpace(Plugin, space, Collection);
}
