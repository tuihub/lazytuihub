using System.Diagnostics.CodeAnalysis;
using System.Text;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

internal static class ResourceLinkResolver
{
    public static void ValidateDeclaredLink(
        string ownerPluginId,
        DeclaredResourceLink link,
        IReadOnlySet<string> declaredPageIds
    )
    {
        if (!ResourceUri.IsPluginKey(link.PluginKey))
            throw new InvalidOperationException(
                $"Plugin '{ownerPluginId}' declared an invalid resource link plugin key '{link.PluginKey}'."
            );
        if (!declaredPageIds.Contains(link.PageId))
            throw new InvalidOperationException(
                $"Plugin '{ownerPluginId}' declared resource link targeting unknown page '{link.PageId}'."
            );
        if (
            string.IsNullOrEmpty(link.ResourcePattern)
            || link.ResourcePattern.StartsWith('/')
            || link.ResourcePattern.EndsWith('/')
        )
            throw new InvalidOperationException(
                $"Plugin '{ownerPluginId}' declared an invalid resource link pattern '{link.ResourcePattern}'."
            );

        foreach (var segment in link.ResourcePattern.Split('/'))
        {
            if (segment.Length == 0)
                throw new InvalidOperationException(
                    $"Plugin '{ownerPluginId}' declared an empty segment in resource link pattern '{link.ResourcePattern}'."
                );
            if (IsCaptureToken(segment))
                continue;
            if (segment.IndexOfAny(['{', '}', '?', '#']) >= 0 || segment.Any(char.IsControl))
                throw new InvalidOperationException(
                    $"Plugin '{ownerPluginId}' declared an invalid literal segment '{segment}' in resource link pattern '{link.ResourcePattern}'."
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

    public static bool TryResolve(
        string uri,
        IReadOnlyList<(string ViewerPluginId, DeclaredResourceLink Link)> activeLinks,
        IReadOnlyList<(string OwnerPluginId, DeclaredPage Page)> activePages,
        [NotNullWhen(true)] out ParsedResourceLink? parsed,
        [NotNullWhen(true)] out string? viewPath
    )
    {
        viewPath = null;
        if (!ResourceUri.TryParseDeepLink(uri, out parsed))
            return false;

        if (string.Equals(parsed.Authority, ResourceUri.CoreAuthority, StringComparison.Ordinal))
            return TryResolveCore(parsed.PathSegments, out viewPath);

        if (parsed.PathSegments.Count == 0)
        {
            viewPath = "/";
            return true;
        }

        var pluginKey = parsed.PathSegments[0];
        if (parsed.PathSegments.Count == 1)
            return TryResolvePluginRoot(pluginKey, activeLinks, activePages, out viewPath);

        return TryResolvePluginResource(pluginKey, parsed, activeLinks, out viewPath);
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
        IReadOnlyList<(string ViewerPluginId, DeclaredResourceLink Link)> activeLinks,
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

        var fallback = activeLinks.FirstOrDefault(entry =>
            string.Equals(entry.Link.PluginKey, pluginKey, StringComparison.Ordinal)
        );
        if (fallback.Link is not null)
        {
            viewPath = $"/plugins/{fallback.ViewerPluginId}/{fallback.Link.PageId}";
            return true;
        }

        viewPath = null;
        return false;
    }

    private static bool TryResolvePluginResource(
        string pluginKey,
        ParsedResourceLink parsed,
        IReadOnlyList<(string ViewerPluginId, DeclaredResourceLink Link)> activeLinks,
        [NotNullWhen(true)] out string? viewPath
    )
    {
        var resourceSegments = parsed.PathSegments.Skip(1).ToArray();
        string? bestViewer = null;
        DeclaredResourceLink? bestLink = null;
        Dictionary<string, string>? bestCaptures = null;
        var bestLiterals = -1;

        foreach (var (viewerPluginId, link) in activeLinks)
        {
            if (!string.Equals(link.PluginKey, pluginKey, StringComparison.Ordinal))
                continue;
            if (!TryMatchPattern(link.ResourcePattern, resourceSegments, out var captures, out var literalCount))
                continue;
            if (literalCount <= bestLiterals)
                continue;
            bestLiterals = literalCount;
            bestViewer = viewerPluginId;
            bestLink = link;
            bestCaptures = captures;
        }

        if (bestViewer is null || bestLink is null || bestCaptures is null)
        {
            viewPath = null;
            return false;
        }

        var suffix = ExpandSubPathTemplate(bestLink.SubPathTemplate, bestCaptures, parsed.QueryParameters);
        viewPath = $"/plugins/{bestViewer}/{bestLink.PageId}{suffix}";
        return true;
    }

    private static bool TryMatchPattern(
        string pattern,
        string[] resourceSegments,
        [NotNullWhen(true)] out Dictionary<string, string>? captures,
        out int literalCount
    )
    {
        var patternSegments = pattern.Split('/');
        if (patternSegments.Length != resourceSegments.Length)
        {
            captures = null;
            literalCount = 0;
            return false;
        }

        captures = new(StringComparer.Ordinal);
        literalCount = 0;
        for (var i = 0; i < patternSegments.Length; i++)
        {
            var token = patternSegments[i];
            if (IsCaptureToken(token))
            {
                captures[token[1..^1]] = resourceSegments[i];
                continue;
            }
            if (!string.Equals(token, resourceSegments[i], StringComparison.Ordinal))
            {
                captures = null;
                literalCount = 0;
                return false;
            }
            literalCount++;
        }
        return true;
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
            if (captures.TryGetValue(key, out var value))
                builder.Append(Uri.EscapeDataString(value));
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

    private static bool IsCaptureToken(string segment)
    {
        if (segment.Length < 3 || segment[0] != '{' || segment[^1] != '}')
            return false;
        for (var i = 1; i < segment.Length - 1; i++)
        {
            var ch = segment[i];
            if (ch is not ((>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_'))
                return false;
        }
        return true;
    }
}
