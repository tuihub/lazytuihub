using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

public sealed record ReflectedResourceNodeInfo(
    string TemplatePath,
    ResourceNodeScope Scope,
    string? OwnerPluginId,
    string SourceType,
    string MemberName
);
