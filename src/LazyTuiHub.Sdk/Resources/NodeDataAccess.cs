namespace LazyTuiHub.Sdk;

public sealed record NodeDataAccess(ResourceNode Resource, AccessMode Mode)
{
    public string ResolveUri() => Resource.ResolveUri();

    public string ResolveUri(string space) => Resource.ResolveUri(space);
}
