using System.Diagnostics.CodeAnalysis;

namespace LazyTuiHub.Sdk;

public static class ResourceUri
{
    public const string Prefix = "lazytuihub://";
    public const string CoreAuthority = "core";
    public const string CoreRoot = "lazytuihub://core";
    public const int MaxUriLength = 2048;
    public const int MaxSpaceIdLength = 63;
    public const string PluginIdPrefix = "lazytuihub.plugin.";

    private const string ReservedSystemAuthority = "system";
    private const string LegacyAccountsSegment = "accounts";
    private const int MinPluginKeyLabels = 2;
    private const int PercentEncodedHexDigits = 2;

    public static string SpaceRoot(string space) => Create(ValidateSpaceId(space));

    public static string PluginInSpace(string plugin, string space) =>
        Create(ValidateSpaceId(space), PluginKey(plugin));

    public static string InSpace(string plugin, string space, params string[] path) =>
        Create([ValidateSpaceId(space), PluginKey(plugin), .. path]);

    public static string SpaceCore(string space, params string[] path) =>
        Create([ValidateSpaceId(space), CoreAuthority, .. path]);

    public static string SpacePage(string space, string plugin, string pageId) =>
        Create(ValidateSpaceId(space), CoreAuthority, "pages", PluginKey(plugin), pageId);

    public static string GlobalPlugin(string plugin, params string[] path) =>
        Create([CoreAuthority, "plugins", PluginKey(plugin), .. path]);

    public static string DeviceRoot(string device) => Create(CoreAuthority, "devices", device);

    public static string DeviceJobs(string device) => Create(CoreAuthority, "devices", device, "jobs");

    public static string SystemControl(string area) => Create(CoreAuthority, "system", area);

    public static bool IsSpaceId(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > MaxSpaceIdLength)
            return false;
        if (
            string.Equals(value, CoreAuthority, StringComparison.Ordinal)
            || string.Equals(value, ReservedSystemAuthority, StringComparison.Ordinal)
        )
            return false;
        if (!IsLowerAsciiAlphaNum(value[0]) || !IsLowerAsciiAlphaNum(value[^1]))
            return false;
        for (var i = 1; i < value.Length - 1; i++)
        {
            var ch = value[i];
            if (!IsLowerAsciiAlphaNum(ch) && ch != '-')
                return false;
        }
        return true;
    }

    public static string ValidateSpaceId(string value) =>
        IsSpaceId(value)
            ? value
            : throw new ArgumentException(
                "Workspace space IDs must be 1..63 lowercase ASCII DNS labels (letters, digits, internal hyphens; 'core' and 'system' are reserved).",
                nameof(value)
            );

    public static bool IsPluginKey(string value)
    {
        if (string.IsNullOrEmpty(value) || value.StartsWith(PluginIdPrefix, StringComparison.Ordinal))
            return false;

        var span = value.AsSpan();
        var labels = 0;
        while (true)
        {
            var dot = span.IndexOf('.');
            var label = dot >= 0 ? span[..dot] : span;
            if (!IsPluginKeyLabel(label))
                return false;
            labels++;
            if (dot < 0)
                return labels >= MinPluginKeyLabels;
            span = span[(dot + 1)..];
        }
    }

    public static string PluginKey(string pluginId)
    {
        ArgumentException.ThrowIfNullOrEmpty(pluginId);
        var key = pluginId.StartsWith(PluginIdPrefix, StringComparison.Ordinal)
            ? pluginId[PluginIdPrefix.Length..]
            : pluginId;
        if (!IsPluginKey(key))
            throw new ArgumentException(
                $"Plugin identifier '{pluginId}' must resolve to a valid dotted lowercase plugin key.",
                nameof(pluginId)
            );
        return key;
    }

    public static string PluginIdFromKey(string pluginKey) =>
        IsPluginKey(pluginKey)
            ? PluginIdPrefix + pluginKey
            : throw new ArgumentException(
                $"Plugin key '{pluginKey}' must contain at least two lowercase dot-separated labels.",
                nameof(pluginKey)
            );

    public static string Create(params string[] path)
    {
        if (path.Length == 0)
            throw new ArgumentException("Provide at least an authority segment.", nameof(path));
        ValidateTopLevel(path);
        var uri = Prefix + string.Join('/', path.Select(Encode));
        if (uri.Length > MaxUriLength)
            throw new ArgumentException(
                $"Resource URI exceeds the maximum length of {MaxUriLength} characters.",
                nameof(path)
            );
        return uri;
    }

    public static string Canonical(string uri)
    {
        ValidateRfc3986Ascii(uri, allowQueryAndFragment: false);
        var segments = ParseCanonicalSegments(uri);
        ValidateTopLevel(segments);
        var canonical = Prefix + string.Join('/', segments.Select(Encode));
        if (!string.Equals(canonical, uri, StringComparison.Ordinal))
            throw new ArgumentException("Provide a canonical RFC 3986 resource URI.", nameof(uri));
        return canonical;
    }

    public static ParsedResourceLink ParseDeepLink(string uri)
    {
        ValidateRfc3986Ascii(uri, allowQueryAndFragment: true);
        if (!uri.StartsWith(Prefix, StringComparison.Ordinal))
            throw new ArgumentException("Provide a LazyTuiHub resource URI.", nameof(uri));

        string? fragment = null;
        var withoutFragment = uri;
        var hashIndex = uri.IndexOf('#');
        if (hashIndex >= 0)
        {
            var rawFragment = uri[(hashIndex + 1)..];
            ValidatePercentEncoding(rawFragment, nameof(uri));
            fragment = Uri.UnescapeDataString(rawFragment);
            if (fragment.Any(char.IsControl))
                throw new ArgumentException("Resource URI fragment cannot contain control characters.", nameof(uri));
            withoutFragment = uri[..hashIndex];
        }

        string? rawQuery = null;
        var baseUri = withoutFragment;
        var queryIndex = withoutFragment.IndexOf('?');
        if (queryIndex >= 0)
        {
            rawQuery = withoutFragment[(queryIndex + 1)..];
            baseUri = withoutFragment[..queryIndex];
        }

        var canonical = Canonical(baseUri);
        var segments = ParseCanonicalSegments(canonical);
        var queryParameters = ParseQuery(rawQuery);
        string? targetNode = null;
        if (queryParameters.TryGetValue("node", out var node) && !string.IsNullOrWhiteSpace(node))
            targetNode = node.Trim();

        return new(canonical, segments[0], segments[1..], targetNode, queryParameters, fragment);
    }

    public static bool TryParseDeepLink(string uri, [NotNullWhen(true)] out ParsedResourceLink? parsed)
    {
        try
        {
            parsed = ParseDeepLink(uri);
            return true;
        }
        catch (ArgumentException)
        {
            parsed = null;
            return false;
        }
    }

    public static bool TryUpgradeLegacyUri(string uri, out string canonical, out AccessMode impliedMode)
    {
        impliedMode = AccessMode.None;
        string[] segments;
        try
        {
            ValidateRfc3986Ascii(uri, allowQueryAndFragment: false);
            segments = ParseCanonicalSegments(uri);
        }
        catch (ArgumentException)
        {
            canonical = string.Empty;
            return false;
        }

        try
        {
            switch (segments)
            {
                case [CoreAuthority, LegacyAccountsSegment, var space, "grants"] when IsSpaceId(space):
                    canonical = SpaceRoot(space);
                    impliedMode = AccessMode.Manage;
                    return true;
                case [CoreAuthority, "devices", var device, "grants"]:
                    canonical = DeviceRoot(device);
                    impliedMode = AccessMode.Manage;
                    return true;
                case [CoreAuthority, "system", LegacyAccountsSegment]:
                    canonical = SystemControl("spaces");
                    return true;
                case [CoreAuthority, ..]:
                    canonical = Create(segments);
                    return true;
                case [LegacyAccountsSegment, var space] when IsSpaceId(space):
                    canonical = SpaceRoot(space);
                    return true;
                case [LegacyAccountsSegment, var space, var plugin, .. var rest] when IsSpaceId(space):
                    canonical = InSpace(plugin, space, rest);
                    return true;
                case [var plugin, LegacyAccountsSegment, var space, .. var rest] when IsSpaceId(space):
                    canonical = InSpace(plugin, space, rest);
                    return true;
                case [var space] when IsSpaceId(space):
                    canonical = SpaceRoot(space);
                    return true;
                case [var space, var plugin, .. var rest] when IsSpaceId(space):
                    canonical = InSpace(plugin, space, rest);
                    return true;
                default:
                    canonical = string.Empty;
                    return false;
            }
        }
        catch (ArgumentException)
        {
            canonical = string.Empty;
            impliedMode = AccessMode.None;
            return false;
        }
    }

    public static bool Covers(string scope, string target) =>
        string.Equals(scope, target, StringComparison.Ordinal)
        || target.StartsWith(scope + "/", StringComparison.Ordinal);

    public static string[] Segments(string uri)
    {
        ValidateRfc3986Ascii(uri, allowQueryAndFragment: false);
        return ParseCanonicalSegments(uri);
    }

    private static string[] ParseCanonicalSegments(string uri)
    {
        if (!uri.StartsWith(Prefix, StringComparison.Ordinal))
            throw new ArgumentException("Provide a LazyTuiHub resource URI.", nameof(uri));

        var body = uri[Prefix.Length..];
        if (body.Length == 0)
            throw new ArgumentException("Provide a LazyTuiHub resource URI authority.", nameof(uri));

        var rawSegments = body.Split('/');
        var authority = rawSegments[0];
        if (authority.IndexOfAny(['@', ':']) >= 0)
            throw new ArgumentException("Resource URI authority cannot contain userinfo or port.", nameof(uri));

        var decoded = new string[rawSegments.Length];
        for (var i = 0; i < rawSegments.Length; i++)
        {
            var raw = rawSegments[i];
            if (raw.Length == 0)
                throw new ArgumentException("Resource URI cannot contain empty path segments.", nameof(uri));
            if (raw.Contains("%2F", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Resource URI segments cannot contain encoded slashes.", nameof(uri));
            ValidatePercentEncoding(raw, nameof(uri));
            var segment = Uri.UnescapeDataString(raw);
            if (segment is "" or "." or ".." || segment.Any(char.IsControl))
                throw new ArgumentException("Provide a nonempty resource identifier.", nameof(uri));
            decoded[i] = segment;
        }

        return decoded;
    }

    private static void ValidateTopLevel(string[] segments)
    {
        var authority = segments[0];
        if (string.Equals(authority, CoreAuthority, StringComparison.Ordinal))
            return;
        if (!IsSpaceId(authority))
            throw new ArgumentException(
                $"Resource URI authority '{authority}' must be '{CoreAuthority}' or a valid space ID.",
                nameof(segments)
            );
        if (
            segments.Length >= 2
            && !string.Equals(segments[1], CoreAuthority, StringComparison.Ordinal)
            && !IsPluginKey(segments[1])
        )
            throw new ArgumentException(
                $"Resource URI segment '{segments[1]}' must be '{CoreAuthority}' or a valid plugin key.",
                nameof(segments)
            );
    }

    private static void ValidateRfc3986Ascii(string uri, bool allowQueryAndFragment)
    {
        ArgumentException.ThrowIfNullOrEmpty(uri);
        if (uri.Length > MaxUriLength)
            throw new ArgumentException(
                $"Resource URI exceeds the maximum length of {MaxUriLength} characters.",
                nameof(uri)
            );
        foreach (var ch in uri)
        {
            if (ch is < '\x21' or > '\x7E')
                throw new ArgumentException("Resource URI must use printable ASCII characters only.", nameof(uri));
            if (ch is '"' or '<' or '>' or '\\' or '^' or '`' or '{' or '|' or '}')
                throw new ArgumentException(
                    $"Resource URI contains disallowed RFC 3986 character '{ch}'.",
                    nameof(uri)
                );
            if (!allowQueryAndFragment && ch is '?' or '#')
                throw new ArgumentException(
                    "Canonical resource URIs cannot contain query or fragment components.",
                    nameof(uri)
                );
        }
    }

    private static Dictionary<string, string> ParseQuery(string? rawQuery)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(rawQuery))
            return result;

        foreach (var part in rawQuery.Split('&'))
        {
            if (part.Length == 0)
                continue;
            var equals = part.IndexOf('=');
            var rawKey = equals >= 0 ? part[..equals] : part;
            var rawValue = equals >= 0 ? part[(equals + 1)..] : string.Empty;
            ValidatePercentEncoding(rawKey, nameof(rawQuery));
            ValidatePercentEncoding(rawValue, nameof(rawQuery));
            var key = Uri.UnescapeDataString(rawKey);
            var value = Uri.UnescapeDataString(rawValue);
            if (key.Length == 0 || key.Any(char.IsControl) || value.Any(char.IsControl))
                throw new ArgumentException("Resource URI query contains an invalid parameter.", nameof(rawQuery));
            result[key] = value;
        }

        return result;
    }

    private static void ValidatePercentEncoding(string raw, string paramName)
    {
        var index = 0;
        while (index < raw.Length)
        {
            if (raw[index] != '%')
            {
                index++;
                continue;
            }
            if (
                index + PercentEncodedHexDigits >= raw.Length
                || !IsHexDigit(raw[index + 1])
                || !IsHexDigit(raw[index + PercentEncodedHexDigits])
            )
                throw new ArgumentException("Resource URI contains malformed percent-encoding.", paramName);
            index += PercentEncodedHexDigits + 1;
        }
    }

    private static bool IsPluginKeyLabel(ReadOnlySpan<char> label)
    {
        if (label.IsEmpty || !IsLowerAsciiAlphaNum(label[0]) || !IsLowerAsciiAlphaNum(label[^1]))
            return false;
        for (var i = 1; i < label.Length - 1; i++)
        {
            var ch = label[i];
            if (!IsLowerAsciiAlphaNum(ch) && (ch != '-' || label[i - 1] == '-'))
                return false;
        }
        return true;
    }

    private static bool IsLowerAsciiAlphaNum(char ch) => ch is (>= 'a' and <= 'z') or (>= '0' and <= '9');

    private static bool IsHexDigit(char ch) => ch is (>= '0' and <= '9') or (>= 'A' and <= 'F') or (>= 'a' and <= 'f');

    internal static string ValidateSegment(string segment, string paramName) =>
        segment is "" or "." or ".." || segment.Any(char.IsControl)
            ? throw new ArgumentException("Provide a nonempty resource identifier.", paramName)
            : segment;

    private static string Encode(string segment) => Uri.EscapeDataString(ValidateSegment(segment, nameof(segment)));
}
