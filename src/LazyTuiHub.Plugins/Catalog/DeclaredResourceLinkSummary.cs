using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

public sealed record DeclaredResourceLinkSummary(
    ResourceNodeScope Scope,
    string PathPattern,
    string PageId,
    string SubPathTemplate
);
