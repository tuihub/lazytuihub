using System.Text.Json;

namespace LazyTuiHub.Sdk;

public sealed class ResourceNode : IResourceNodeInfo
{
    private const string SpaceAuthorityPlaceholder = "{space}";

    private readonly ResourceNode? parent;
    private readonly IResourceAccess access;
    private readonly IAuthorizationFlowService? authorization;
    private readonly bool isAuthorityRoot;

    internal ResourceNode(
        ResourceNode? parent,
        string segment,
        ResourceNodeScope scope,
        IResourceAccess access,
        IAuthorizationFlowService? authorization = null,
        string? ownerPluginId = null,
        bool isAuthorityRoot = false
    )
    {
        ArgumentNullException.ThrowIfNull(access);
        this.parent = parent;
        Segment = isAuthorityRoot ? segment : ResourceUri.ValidateSegment(segment, nameof(segment));
        Scope = scope;
        this.access = access;
        this.authorization = authorization;
        OwnerPluginId = ownerPluginId;
        this.isAuthorityRoot = isAuthorityRoot;
    }

    public string Segment { get; }
    public ResourceNodeScope Scope { get; }
    public string? OwnerPluginId { get; }
    public string CurrentSpace => access.Space;

    // Wraps parent in a distinct read-only view so callers holding a child handle cannot
    // downcast or escape via Parent to derive sibling nodes under an unowned parent.
    public IResourceNodeInfo? Parent => parent is null ? null : new ReadOnlyNodeView(parent);

    internal static ResourceNode CreateSpaceRoot(
        IResourceAccess access,
        IAuthorizationFlowService? authorization = null
    ) =>
        new(
            parent: null,
            SpaceAuthorityPlaceholder,
            ResourceNodeScope.Space,
            access,
            authorization,
            ownerPluginId: null,
            isAuthorityRoot: true
        );

    internal static ResourceNode CreateGlobalCoreRoot(
        IResourceAccess access,
        IAuthorizationFlowService? authorization = null
    ) =>
        new(
            parent: null,
            ResourceUri.CoreAuthority,
            ResourceNodeScope.Global,
            access,
            authorization,
            ownerPluginId: null,
            isAuthorityRoot: true
        );

    internal static ResourceNode CreateSpaceCoreRoot(
        IResourceAccess access,
        IAuthorizationFlowService? authorization = null
    )
    {
        var root = CreateSpaceRoot(access, authorization);
        return new(root, ResourceUri.CoreAuthority, ResourceNodeScope.Space, access, authorization);
    }

    internal static ResourceNode CreateSpacePluginRoot(
        string pluginId,
        IResourceAccess access,
        IAuthorizationFlowService? authorization = null
    )
    {
        var pluginKey = ResourceUri.PluginKey(pluginId);
        var root = CreateSpaceRoot(access, authorization);
        return new(root, pluginKey, ResourceNodeScope.Space, access, authorization, ownerPluginId: pluginId);
    }

    internal static ResourceNode CreateGlobalPluginRoot(
        string pluginId,
        IResourceAccess access,
        IAuthorizationFlowService? authorization = null
    )
    {
        var pluginKey = ResourceUri.PluginKey(pluginId);
        var coreRoot = CreateGlobalCoreRoot(access, authorization);
        var pluginsRoot = new ResourceNode(coreRoot, "plugins", ResourceNodeScope.Global, access, authorization);
        return new(pluginsRoot, pluginKey, ResourceNodeScope.Global, access, authorization, ownerPluginId: pluginId);
    }

    public ResourceNode Child(string segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        return new(this, segment, Scope, access, authorization, OwnerPluginId);
    }

    public ResourceNode Child(params string[] segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        var current = this;
        foreach (var segment in segments)
            current = current.Child(segment);
        return current;
    }

    public string ResolveUri() =>
        Scope == ResourceNodeScope.Global ? ResolveUriCore(ResourceUri.CoreAuthority) : ResolveUriCore(access.Space);

    public string ResolveUri(string space)
    {
        if (Scope == ResourceNodeScope.Global)
            return ResolveUriCore(ResourceUri.CoreAuthority);
        return ResolveUriCore(ResourceUri.ValidateSpaceId(space));
    }

    public IReadOnlyList<string> TemplateSegments()
    {
        var segments = new List<string>();
        for (var current = this; current is not null && !current.isAuthorityRoot; current = current.parent)
            segments.Add(current.Segment);
        segments.Reverse();
        return segments;
    }

    public bool Allows(AccessMode mode) => access.Allows(ResolveUri(), mode);

    public bool IsExplicitlyDenied(AccessMode mode) => access.IsExplicitlyDenied(ResolveUri(), mode);

    public void Require(AccessMode mode) => access.Require(ResolveUri(), mode);

    public CollectionReadScope ReadScope() => access.ReadScope(ResolveUri());

    public string[]? ReadableChildren() => access.ReadableChildren(ResolveUri());

    public object ReadableChildrenJson() =>
        ReadableChildren() is { } ids ? JsonSerializer.Serialize(ids) : DBNull.Value;

    public object ExcludedChildrenJson() =>
        access.ExcludedChildren(ResolveUri()) is { } ids ? JsonSerializer.Serialize(ids) : DBNull.Value;

    public ValueTask<AuthorizationFlowRecord> InitiateAuthorizationAsync(
        AccessMode mode,
        string? reason = null,
        string? targetSubject = null,
        string subjectKind = "principal",
        bool isDeny = false,
        IReadOnlyDictionary<string, string>? metadata = null,
        CancellationToken cancellationToken = default
    )
    {
        if (authorization is null)
            throw new InvalidOperationException("No authorization flow service is configured for this resource node.");
        return authorization.InitiateAsync(
            new(ResolveUri(), mode, targetSubject, subjectKind, isDeny, reason, metadata),
            cancellationToken
        );
    }

    public override string ToString()
    {
        var segments = TemplateSegments();
        var authority = Scope == ResourceNodeScope.Global ? ResourceUri.CoreAuthority : SpaceAuthorityPlaceholder;
        return segments.Count == 0
            ? ResourceUri.Prefix + authority
            : $"{ResourceUri.Prefix}{authority}/{string.Join('/', segments)}";
    }

    private string ResolveUriCore(string authority)
    {
        var segments = TemplateSegments();
        if (segments.Count == 0)
            return ResourceUri.Create(authority);
        var full = new string[segments.Count + 1];
        full[0] = authority;
        for (var i = 0; i < segments.Count; i++)
            full[i + 1] = segments[i];
        return ResourceUri.Create(full);
    }

    private sealed class ReadOnlyNodeView(ResourceNode node) : IResourceNodeInfo
    {
        public string Segment => node.Segment;
        public ResourceNodeScope Scope => node.Scope;
        public string? OwnerPluginId => node.OwnerPluginId;
        public IResourceNodeInfo? Parent => node.Parent;

        public string ResolveUri() => node.ResolveUri();

        public string ResolveUri(string space) => node.ResolveUri(space);

        public IReadOnlyList<string> TemplateSegments() => node.TemplateSegments();

        public override string ToString() => node.ToString();
    }
}
