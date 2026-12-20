namespace LazyTuiHub.Sdk;

public interface IResourceNodeInfo
{
    string Segment { get; }
    ResourceNodeScope Scope { get; }
    IResourceNodeInfo? Parent { get; }
    string? OwnerPluginId { get; }

    string ResolveUri();
    string ResolveUri(string space);
    IReadOnlyList<string> TemplateSegments();
}
