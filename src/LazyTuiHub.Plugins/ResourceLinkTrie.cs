using System.Diagnostics.CodeAnalysis;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

internal sealed class ResourceLinkTrie
{
    public sealed record CompiledTarget(string ViewerPluginId, string PageId, string SubPathTemplate);

    private sealed class TrieNode
    {
        public Dictionary<string, TrieNode>? StaticChildren { get; set; }
        public List<(string ParamName, TrieNode Child)>? ParamChildren { get; set; }
        public (string ParamName, CompiledTarget Target)? WildcardTarget { get; set; }
        public CompiledTarget? Target { get; set; }
    }

    public static ResourceLinkTrie Empty { get; } = new();

    private readonly TrieNode spaceRoot = new();
    private readonly TrieNode globalRoot = new();

    public void Add(
        ResourceNodeScope scope,
        IReadOnlyList<string> patternSegments,
        string viewerPluginId,
        string pageId,
        string subPathTemplate
    )
    {
        var current = scope == ResourceNodeScope.Global ? globalRoot : spaceRoot;
        var target = new CompiledTarget(viewerPluginId, pageId, subPathTemplate);
        for (var i = 0; i < patternSegments.Count; i++)
        {
            var token = patternSegments[i];
            if (ResourceLinkResolver.TryParseWildcardToken(token, out var wildcardName))
            {
                current.WildcardTarget ??= (wildcardName, target);
                return;
            }
            if (ResourceLinkResolver.TryParseCaptureToken(token, out var paramName))
            {
                current.ParamChildren ??= [];
                var existing = current.ParamChildren.FirstOrDefault(item =>
                    string.Equals(item.ParamName, paramName, StringComparison.Ordinal)
                );
                if (existing.Child is not null)
                {
                    current = existing.Child;
                    continue;
                }
                var nextParam = new TrieNode();
                current.ParamChildren.Add((paramName, nextParam));
                current = nextParam;
                continue;
            }
            current.StaticChildren ??= new(StringComparer.Ordinal);
            if (!current.StaticChildren.TryGetValue(token, out var nextStatic))
            {
                nextStatic = new TrieNode();
                current.StaticChildren[token] = nextStatic;
            }
            current = nextStatic;
        }
        current.Target ??= target;
    }

    public bool TryMatch(
        ResourceNodeScope scope,
        IReadOnlyList<string> pathSegments,
        [NotNullWhen(true)] out CompiledTarget? target,
        [NotNullWhen(true)] out Dictionary<string, string>? captures
    )
    {
        var root = scope == ResourceNodeScope.Global ? globalRoot : spaceRoot;
        var working = new Dictionary<string, string>(StringComparer.Ordinal);
        if (TryMatchNode(root, pathSegments, 0, working, out target))
        {
            captures = working;
            return true;
        }
        target = null;
        captures = null;
        return false;
    }

    private static bool TryMatchNode(
        TrieNode node,
        IReadOnlyList<string> segments,
        int index,
        Dictionary<string, string> captures,
        [NotNullWhen(true)] out CompiledTarget? target
    )
    {
        if (index == segments.Count)
        {
            if (node.Target is not null)
            {
                target = node.Target;
                return true;
            }
            if (node.WildcardTarget is { } emptyWildcard)
            {
                captures[emptyWildcard.ParamName] = string.Empty;
                target = emptyWildcard.Target;
                return true;
            }
            target = null;
            return false;
        }

        var segment = segments[index];
        if (
            node.StaticChildren is not null
            && node.StaticChildren.TryGetValue(segment, out var staticChild)
            && TryMatchNode(staticChild, segments, index + 1, captures, out target)
        )
            return true;

        if (node.ParamChildren is not null)
        {
            foreach (var (paramName, paramChild) in node.ParamChildren)
            {
                var hadPrevious = captures.TryGetValue(paramName, out var previous);
                captures[paramName] = segment;
                if (TryMatchNode(paramChild, segments, index + 1, captures, out target))
                    return true;
                if (hadPrevious)
                    captures[paramName] = previous!;
                else
                    captures.Remove(paramName);
            }
        }

        if (node.WildcardTarget is { } wildcard)
        {
            captures[wildcard.ParamName] = string.Join('/', segments.Skip(index));
            target = wildcard.Target;
            return true;
        }

        target = null;
        return false;
    }
}
