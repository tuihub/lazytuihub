using System.Diagnostics.CodeAnalysis;
using System.Text;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

internal static class ResourceLinkResolver
{
    private const int SpacePageSegmentCount = 4;
    private const int SpacePagePluginKeyIndex = 2;
    private const int SpacePageIdIndex = 3;
    private const int CaptureWrapperLength = 2;
    private const int WildcardWrapperLength = 3;
    private const int WildcardNameStartIndex = 2;
    private const int MinCaptureTokenLength = 3;
    private const int MinWildcardTokenLength = 4;

    public static DeclaredResourceLinkSummary Summarize(DeclaredResourceLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return new(link.Scope, link.PathPattern, link.PageId, link.SubPathTemplate);
    }

    public static void ValidateDeclaredLink(
        string ownerPluginId,
        DeclaredResourceLink link,
        IReadOnlySet<string> declaredPageIds
    )
    {
        ArgumentNullException.ThrowIfNull(link);
        if (!declaredPageIds.Contains(link.PageId))
            throw new InvalidOperationException(
                $"Plugin '{ownerPluginId}' declared resource link targeting unknown page '{link.PageId}'."
            );

        if (
            string.IsNullOrEmpty(link.PathPattern)
            || link.PathPattern.StartsWith('/')
            || link.PathPattern.EndsWith('/')
        )
            throw new InvalidOperationException(
                $"Plugin '{ownerPluginId}' declared an invalid resource link pattern '{link.PathPattern}'."
            );

        var parts = link.PathPattern.Split('/');
        if (
            link.Scope == ResourceNodeScope.Space
            && !string.Equals(parts[0], ResourceUri.CoreAuthority, StringComparison.Ordinal)
            && !ResourceUri.IsPluginKey(parts[0])
        )
            throw new InvalidOperationException(
                $"Plugin '{ownerPluginId}' declared an invalid space resource link prefix '{parts[0]}'."
            );

        for (var i = 0; i < parts.Length; i++)
        {
            var segment = parts[i];
            if (segment.Length == 0)
                throw new InvalidOperationException(
                    $"Plugin '{ownerPluginId}' declared an empty segment in resource link pattern '{link.PathPattern}'."
                );
            if (TryParseWildcardToken(segment, out _))
            {
                if (i != parts.Length - 1)
                    throw new InvalidOperationException(
                        $"Plugin '{ownerPluginId}' declared wildcard segment '{segment}' before the end of '{link.PathPattern}'."
                    );
                continue;
            }
            if (TryParseCaptureToken(segment, out _))
                continue;
            if (segment.IndexOfAny(['{', '}', '?', '#']) >= 0 || segment.Any(char.IsControl))
                throw new InvalidOperationException(
                    $"Plugin '{ownerPluginId}' declared an invalid literal segment '{segment}' in resource link pattern '{link.PathPattern}'."
                );
        }

        if (
            link.SubPathTemplate is null
            || link.SubPathTemplate.Contains("://", StringComparison.Ordinal)
            || link.SubPathTemplate.Contains('#')
            || link.SubPathTemplate.Any(char.IsControl)
        )
            throw new InvalidOperationException(
                $"Plugin '{ownerPluginId}' declared an invalid resource link template '{link.SubPathTemplate}'."
            );
    }

    public static ResourceLinkTrie BuildTrie(
        IEnumerable<(string ViewerPluginId, DeclaredResourceLinkSummary Link)> activeLinks
    )
    {
        var trie = new ResourceLinkTrie();
        foreach (var (viewerPluginId, link) in activeLinks)
        {
            var segments = link.PathPattern.Length == 0 ? [] : link.PathPattern.Split('/');
            trie.Add(link.Scope, segments, viewerPluginId, link.PageId, link.SubPathTemplate);
        }
        return trie;
    }

    public static bool TryResolve(
        string uri,
        ResourceLinkTrie trie,
        IReadOnlyList<(string ViewerPluginId, DeclaredResourceLinkSummary Link)> activeLinks,
        IReadOnlyList<(string OwnerPluginId, DeclaredPage Page)> activePages,
        [NotNullWhen(true)] out ParsedResourceLink? parsed,
        [NotNullWhen(true)] out string? viewPath
    )
    {
        viewPath = null;
        if (!ResourceUri.TryParseDeepLink(uri, out parsed))
            return false;

        if (string.Equals(parsed.Authority, ResourceUri.CoreAuthority, StringComparison.Ordinal))
        {
            if (TryResolveCore(parsed.PathSegments, out viewPath))
                return true;
            if (
                trie.TryMatch(
                    ResourceNodeScope.Global,
                    parsed.PathSegments,
                    out var globalTarget,
                    out var globalCaptures
                )
            )
            {
                viewPath = BuildViewPath(globalTarget, globalCaptures, parsed.QueryParameters);
                return true;
            }
            return false;
        }

        if (parsed.PathSegments.Count == 0)
        {
            viewPath = "/";
            return true;
        }

        // O(1) bijection for framework-managed space page nodes:
        // lazytuihub://<space>/core/pages/<pluginKey>/<pageId> -> /plugins/<pluginId>/<pageId>
        if (TryResolveSpaceCorePage(parsed.PathSegments, activePages, out viewPath))
            return true;

        if (trie.TryMatch(ResourceNodeScope.Space, parsed.PathSegments, out var spaceTarget, out var spaceCaptures))
        {
            viewPath = BuildViewPath(spaceTarget, spaceCaptures, parsed.QueryParameters);
            return true;
        }

        if (parsed.PathSegments.Count == 1 && ResourceUri.IsPluginKey(parsed.PathSegments[0]))
            return TryResolvePluginRoot(parsed.PathSegments[0], activeLinks, activePages, out viewPath);

        return false;
    }

    public static bool TryResolve(
        string uri,
        IReadOnlyList<(string ViewerPluginId, DeclaredResourceLinkSummary Link)> activeLinks,
        IReadOnlyList<(string OwnerPluginId, DeclaredPage Page)> activePages,
        [NotNullWhen(true)] out ParsedResourceLink? parsed,
        [NotNullWhen(true)] out string? viewPath
    ) => TryResolve(uri, BuildTrie(activeLinks), activeLinks, activePages, out parsed, out viewPath);

    private static bool TryResolveSpaceCorePage(
        IReadOnlyList<string> segments,
        IReadOnlyList<(string OwnerPluginId, DeclaredPage Page)> activePages,
        [NotNullWhen(true)] out string? viewPath
    )
    {
        if (
            segments.Count == SpacePageSegmentCount
            && string.Equals(segments[0], ResourceUri.CoreAuthority, StringComparison.Ordinal)
            && string.Equals(segments[1], "pages", StringComparison.Ordinal)
            && ResourceUri.IsPluginKey(segments[SpacePagePluginKeyIndex])
        )
        {
            var pluginId = ResourceUri.PluginIdFromKey(segments[SpacePagePluginKeyIndex]);
            var pageId = segments[SpacePageIdIndex];
            if (
                activePages.Any(entry =>
                    string.Equals(entry.OwnerPluginId, pluginId, StringComparison.Ordinal)
                    && string.Equals(entry.Page.Id, pageId, StringComparison.Ordinal)
                )
            )
            {
                viewPath = $"/plugins/{pluginId}/{pageId}";
                return true;
            }
        }
        viewPath = null;
        return false;
    }

    private static bool TryResolveCore(IReadOnlyList<string> segments, [NotNullWhen(true)] out string? viewPath)
    {
        viewPath = segments switch
        {
            [] => "/settings/account",
            ["system", "users" or "spaces" or "devices"] => "/settings/account",
            ["system", "operations"] => "/nodes",
            ["devices", ..] => "/nodes",
            _ => null,
        };
        return viewPath is not null;
    }

    private static bool TryResolvePluginRoot(
        string pluginKey,
        IReadOnlyList<(string ViewerPluginId, DeclaredResourceLinkSummary Link)> activeLinks,
        IReadOnlyList<(string OwnerPluginId, DeclaredPage Page)> activePages,
        [NotNullWhen(true)] out string? viewPath
    )
    {
        var pluginId = ResourceUri.PluginIdFromKey(pluginKey);
        var ownedPage = activePages
            .Where(entry => string.Equals(entry.OwnerPluginId, pluginId, StringComparison.Ordinal))
            .OrderBy(entry => entry.Page.Order)
            .ThenBy(entry => entry.Page.Id, StringComparer.Ordinal)
            .FirstOrDefault();
        if (ownedPage.Page is not null)
        {
            viewPath = $"/plugins/{ownedPage.OwnerPluginId}/{ownedPage.Page.Id}";
            return true;
        }

        var prefix = pluginKey + "/";
        var fallback = activeLinks.FirstOrDefault(entry =>
            entry.Link.Scope == ResourceNodeScope.Space
            && (
                string.Equals(entry.Link.PathPattern, pluginKey, StringComparison.Ordinal)
                || entry.Link.PathPattern.StartsWith(prefix, StringComparison.Ordinal)
            )
        );
        if (fallback.Link is not null)
        {
            viewPath = $"/plugins/{fallback.ViewerPluginId}/{fallback.Link.PageId}";
            return true;
        }

        viewPath = null;
        return false;
    }

    private static string BuildViewPath(
        ResourceLinkTrie.CompiledTarget target,
        IReadOnlyDictionary<string, string> captures,
        IReadOnlyDictionary<string, string> queryParameters
    )
    {
        var suffix = ExpandSubPathTemplate(target.SubPathTemplate, captures, queryParameters);
        return $"/plugins/{target.ViewerPluginId}/{target.PageId}{suffix}";
    }

    private static string ExpandSubPathTemplate(
        string template,
        IReadOnlyDictionary<string, string> captures,
        IReadOnlyDictionary<string, string> queryParameters
    )
    {
        if (template.Length == 0)
            return string.Empty;

        var queryIndex = template.IndexOf('?');
        var pathTemplate = queryIndex >= 0 ? template[..queryIndex] : template;
        var queryTemplate = queryIndex >= 0 ? template[(queryIndex + 1)..] : null;

        var expandedPath = ExpandPathPart(pathTemplate, captures);
        var expandedQuery = ExpandQueryPart(queryTemplate, captures, queryParameters);
        return expandedQuery.Length == 0 ? expandedPath : $"{expandedPath}?{expandedQuery}";
    }

    private static string ExpandPathPart(string pathTemplate, IReadOnlyDictionary<string, string> captures)
    {
        if (pathTemplate.Length == 0)
            return string.Empty;

        var builder = new StringBuilder(pathTemplate.Length + 16);
        if (pathTemplate[0] != '/')
            builder.Append('/');

        var index = 0;
        while (index < pathTemplate.Length)
        {
            var open = pathTemplate.IndexOf('{', index);
            if (open < 0)
            {
                builder.Append(pathTemplate, index, pathTemplate.Length - index);
                break;
            }
            builder.Append(pathTemplate, index, open - index);
            var close = pathTemplate.IndexOf('}', open + 1);
            if (close < 0)
            {
                builder.Append(pathTemplate, open, pathTemplate.Length - open);
                break;
            }
            var key = pathTemplate[(open + 1)..close];
            if (key.StartsWith('*'))
            {
                var wildcardKey = key[1..];
                if (captures.TryGetValue(wildcardKey, out var rest) && rest.Length > 0)
                    builder.Append(string.Join('/', rest.Split('/').Select(Uri.EscapeDataString)));
            }
            else if (captures.TryGetValue(key, out var value))
            {
                builder.Append(Uri.EscapeDataString(value));
            }
            index = close + 1;
        }

        return builder.ToString();
    }

    private static string ExpandQueryPart(
        string? queryTemplate,
        IReadOnlyDictionary<string, string> captures,
        IReadOnlyDictionary<string, string> queryParameters
    )
    {
        if (string.IsNullOrEmpty(queryTemplate))
            return string.Empty;

        var pairs = new List<string>();
        foreach (var entry in queryTemplate.Split('&'))
        {
            if (entry.Length == 0)
                continue;
            var equals = entry.IndexOf('=');
            var key = equals >= 0 ? entry[..equals] : entry;
            var valueTemplate = equals >= 0 ? entry[(equals + 1)..] : string.Empty;
            if (!TryExpandQueryValue(valueTemplate, captures, queryParameters, out var expandedValue))
                continue;
            pairs.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(expandedValue)}");
        }

        return string.Join('&', pairs);
    }

    private static bool TryExpandQueryValue(
        string valueTemplate,
        IReadOnlyDictionary<string, string> captures,
        IReadOnlyDictionary<string, string> queryParameters,
        out string expanded
    )
    {
        var builder = new StringBuilder(valueTemplate.Length + 16);
        var index = 0;
        while (index < valueTemplate.Length)
        {
            var open = valueTemplate.IndexOf('{', index);
            if (open < 0)
            {
                builder.Append(valueTemplate, index, valueTemplate.Length - index);
                break;
            }
            builder.Append(valueTemplate, index, open - index);
            var close = valueTemplate.IndexOf('}', open + 1);
            if (close < 0)
            {
                builder.Append(valueTemplate, open, valueTemplate.Length - open);
                break;
            }
            var token = valueTemplate[(open + 1)..close];
            if (token.StartsWith('?'))
            {
                var queryKey = token[1..];
                if (!queryParameters.TryGetValue(queryKey, out var queryValue) || string.IsNullOrEmpty(queryValue))
                {
                    expanded = string.Empty;
                    return false;
                }
                builder.Append(queryValue);
            }
            else if (captures.TryGetValue(token, out var captureValue))
            {
                builder.Append(captureValue);
            }
            index = close + 1;
        }

        expanded = builder.ToString();
        return true;
    }

    internal static bool TryParseCaptureToken(string segment, out string name)
    {
        if (
            segment.Length >= MinCaptureTokenLength
            && segment[0] == '{'
            && segment[^1] == '}'
            && IsIdentifier(segment.AsSpan(1, segment.Length - CaptureWrapperLength))
        )
        {
            name = segment[1..^1];
            return true;
        }
        name = string.Empty;
        return false;
    }

    internal static bool TryParseWildcardToken(string segment, out string name)
    {
        if (
            segment.Length >= MinWildcardTokenLength
            && segment[0] == '{'
            && segment[1] == '*'
            && segment[^1] == '}'
            && IsIdentifier(segment.AsSpan(WildcardNameStartIndex, segment.Length - WildcardWrapperLength))
        )
        {
            name = segment[WildcardNameStartIndex..^1];
            return true;
        }
        name = string.Empty;
        return false;
    }

    private static bool IsIdentifier(ReadOnlySpan<char> span)
    {
        if (span.IsEmpty)
            return false;
        foreach (var ch in span)
        {
            if (ch is not ((>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_'))
                return false;
        }
        return true;
    }
}
