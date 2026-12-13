using LazyTuiHub.Framework;

namespace LazyTuiHub.Nodes;

public sealed record FetchRequest(
    Uri Uri,
    DataReference Source,
    string Method = "GET",
    IReadOnlyDictionary<string, string>? Headers = null,
    ReadOnlyMemory<byte> Body = default,
    string? ContentType = null
);
