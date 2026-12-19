namespace LazyTuiHub.Sdk;

public sealed record DeclaredResourceLink(
    string PluginKey,
    string ResourcePattern,
    string PageId,
    string SubPathTemplate
);
