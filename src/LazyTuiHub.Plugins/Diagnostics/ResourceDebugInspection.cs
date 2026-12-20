using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

public sealed record ResourceDebugInspection(
    string CanonicalUri,
    string Authority,
    IReadOnlyList<string> PathSegments,
    ResourceNodeScope Scope,
    string? OwnerPluginId,
    ReflectedResourceNodeInfo? MatchedNode,
    IReadOnlyList<string> RemainingSegments,
    AccessMode EffectiveMode,
    IReadOnlyList<ResourceDebugGrantMatch> CoveringGrants,
    string? ResolvedViewPath,
    IReadOnlyList<string> RelatedCapabilityGroups
);
