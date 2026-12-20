namespace LazyTuiHub.Sdk;

public interface IPluginAccess
{
    string PluginId { get; }
    string CurrentSpace { get; }

    string ResourceUriFor(string collection, string? itemId = null);
    bool Allows(string collection, AccessMode mode, string? itemId = null);
    void Require(string collection, AccessMode mode, string? itemId = null);
    CollectionReadScope ReadScope(string collection);
    string[]? ReadableChildren(string collection);
    object ReadableChildrenJson(string collection);
    object ExcludedChildrenJson(string collection);
}
