namespace LazyTuiHub.Sdk;

public sealed record FetchRequest(
    Uri Uri,
    DataReference Source,
    string Method = "GET",
    IReadOnlyDictionary<string, string>? Headers = null,
    ReadOnlyMemory<byte> Body = default,
    string? ContentType = null
);
