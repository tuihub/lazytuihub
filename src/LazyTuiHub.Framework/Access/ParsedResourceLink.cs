namespace LazyTuiHub.Framework;

public sealed record ParsedResourceLink(
    string CanonicalUri,
    string Authority,
    IReadOnlyList<string> PathSegments,
    string? TargetNode,
    IReadOnlyDictionary<string, string> QueryParameters,
    string? Fragment
);
