using System.Net;

namespace LazyTuiHub.Sdk;

public sealed record AccessRequestEnvironment(
    IPAddress? RemoteIp,
    DateTimeOffset TimestampUtc,
    bool IsHttps,
    string? BearerToken = null,
    string? RequestedSpace = null,
    IReadOnlyDictionary<string, string>? Headers = null
)
{
    public string? Header(string name)
    {
        if (Headers is null)
            return null;
        if (Headers.TryGetValue(name, out var direct))
            return direct;
        return Headers
            .Where(entry => string.Equals(entry.Key, name, StringComparison.OrdinalIgnoreCase))
            .Select(entry => entry.Value)
            .FirstOrDefault();
    }
}
