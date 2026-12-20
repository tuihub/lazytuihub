using System.Text.Json;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed class PluginAccess(string pluginId, ResourceAccess access) : IPluginAccess
{
    public string PluginId => pluginId;
    public string CurrentSpace => access.Space;

    public string ResourceUriFor(string collection, string? itemId = null) =>
        itemId is null
            ? ResourceUri.InSpace(pluginId, access.Space, collection)
            : ResourceUri.InSpace(pluginId, access.Space, collection, itemId);

    public bool Allows(string collection, AccessMode mode, string? itemId = null) =>
        access.Allows(ResourceUriFor(collection, itemId), mode);

    public void Require(string collection, AccessMode mode, string? itemId = null) =>
        access.Require(ResourceUriFor(collection, itemId), mode);

    public CollectionReadScope ReadScope(string collection) => access.ReadScope(ResourceUriFor(collection));

    public string[]? ReadableChildren(string collection) => access.ReadableChildren(ResourceUriFor(collection));

    public object ReadableChildrenJson(string collection) =>
        ReadableChildren(collection) is { } ids ? JsonSerializer.Serialize(ids) : DBNull.Value;

    public object ExcludedChildrenJson(string collection) =>
        access.ExcludedChildren(ResourceUriFor(collection)) is { } ids ? JsonSerializer.Serialize(ids) : DBNull.Value;
}
