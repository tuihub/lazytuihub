using System.Diagnostics.CodeAnalysis;

namespace LazyTuiHub.Client;

public static class WorkspaceEndpoint
{
    [SuppressMessage(
        "Code Smell",
        "S1075:URIs should not be hardcoded",
        Justification = "URI paths use the slash separator on every operating system."
    )]
    public static Uri Parse(string endpoint)
    {
        if (
            !Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Fragment)
            || !string.IsNullOrEmpty(uri.Query)
        )
            throw new ArgumentException(
                "Enter an HTTPS server URL without credentials, a query, or a fragment.",
                nameof(endpoint)
            );
        return new UriBuilder(uri) { Path = uri.AbsolutePath.TrimEnd('/') + '/' }.Uri;
    }
}
