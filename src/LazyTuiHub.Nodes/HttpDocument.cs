using System.Net;
using System.Text.Json.Serialization;
using LazyTuiHub.Framework;

namespace LazyTuiHub.Nodes;

public sealed class HttpDocument(
    Uri uri,
    byte[] content,
    DataReference source,
    int statusCode = (int)HttpStatusCode.OK,
    string? contentType = null,
    IReadOnlyDictionary<string, string>? headers = null
)
{
    [JsonConstructor]
    public HttpDocument(
        Uri uri,
        ReadOnlyMemory<byte> content,
        DataReference source,
        int statusCode = (int)HttpStatusCode.OK,
        string? contentType = null,
        IReadOnlyDictionary<string, string>? headers = null
    )
        : this(uri, content.ToArray(), source, statusCode, contentType, headers) { }

    public Uri Uri { get; } = uri;
    public ReadOnlyMemory<byte> Content => content;
    public DataReference Source { get; } = source;
    public int StatusCode { get; } = statusCode;
    public string? ContentType { get; } = contentType;
    public IReadOnlyDictionary<string, string>? Headers { get; } = headers;

    public Stream OpenRead() => new MemoryStream(content, writable: false);
}
