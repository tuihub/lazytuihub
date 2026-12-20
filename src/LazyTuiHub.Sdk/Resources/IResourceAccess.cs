namespace LazyTuiHub.Sdk;

public interface IResourceAccess
{
    const string LocalSpace = "local";

    string Space { get; }
    bool Allows(string uri, AccessMode mode);
    bool IsExplicitlyDenied(string uri, AccessMode mode);
    void Require(string uri, AccessMode mode);
    IReadOnlyDictionary<string, AccessMode> Check(IEnumerable<string> uris);
    IReadOnlyList<UriGrant> Within(string scope);
    CollectionReadScope ReadScope(string collection);
    string[]? ReadableChildren(string collection);
    string[]? ExcludedChildren(string collection);
}
