namespace LazyTuiHub.Sdk;

public sealed record ParsedResourceLink(
    string CanonicalUri,
    string Authority,
    IReadOnlyList<string> PathSegments,
    string? TargetNode,
    IReadOnlyDictionary<string, string> QueryParameters,
    string? Fragment
);
