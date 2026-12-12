using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Cryptography;
using LazyTuiHub.Plugins;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Configuration;

namespace LazyTuiHub.Web.Hosting;

internal sealed class WebAssetStore
{
    private const string ShellResourcePrefix = "LazyTuiHub.WebShell/";
    private const string PluginResourcePrefix = "LazyTuiHub.WebUi/";
    private readonly Assembly shellAssembly = typeof(WebAssetStore).Assembly;
    private readonly PluginRuntime plugins;
    private readonly ConcurrentDictionary<string, string> shellEtags = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(string PluginId, string Resource), string> pluginEtags = new();
    private readonly FileExtensionContentTypeProvider contentTypes = CreateContentTypes();
    private readonly string? devRoot;

    public WebAssetStore(IConfiguration configuration, PluginRuntime plugins)
    {
        this.plugins = plugins;
        var configured = configuration["LAZYTUIHUB_WEB_DEV_ROOT"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var full = Path.GetFullPath(configured);
            if (Directory.Exists(full))
                devRoot = full.EndsWith(Path.DirectorySeparatorChar) ? full : full + Path.DirectorySeparatorChar;
        }
    }

    public string ContentType(string path) =>
        contentTypes.TryGetContentType(path, out var mime) ? mime : "application/octet-stream";

    public bool TryOpen(string relativePath, out Stream? stream, out string etag)
    {
        stream = null;
        etag = string.Empty;
        if (NormalizePath(relativePath) is not { } normalized)
            return false;
        if (devRoot is not null)
            return TryOpenPhysical(normalized, out stream, out etag);
        var resource = ShellResourcePrefix + normalized;
        if (shellAssembly.GetManifestResourceInfo(resource) is null)
            return false;
        etag = shellEtags.GetOrAdd(resource, key => ComputeEmbeddedEtag(shellAssembly, key));
        stream = shellAssembly.GetManifestResourceStream(resource);
        return stream is not null;
    }

    public bool HasPluginAsset(string pluginId, string relativePath) =>
        plugins.TryGetActiveAssembly(pluginId, out var assembly)
        && NormalizePath(relativePath) is { } normalized
        && assembly.GetManifestResourceInfo(PluginResourcePrefix + normalized) is not null;

    public bool TryOpenPluginAsset(string pluginId, string relativePath, out Stream? stream, out string etag)
    {
        stream = null;
        etag = string.Empty;
        if (
            !plugins.TryGetActiveAssembly(pluginId, out var assembly)
            || NormalizePath(relativePath) is not { } normalized
        )
            return false;
        var resource = PluginResourcePrefix + normalized;
        if (assembly.GetManifestResourceInfo(resource) is null)
            return false;
        etag = pluginEtags.GetOrAdd((pluginId, resource), key => ComputeEmbeddedEtag(assembly, key.Resource));
        stream = assembly.GetManifestResourceStream(resource);
        return stream is not null;
    }

    private bool TryOpenPhysical(string normalized, out Stream? stream, out string etag)
    {
        stream = null;
        etag = string.Empty;
        var candidate = Path.GetFullPath(Path.Combine(devRoot!, normalized.Replace('/', Path.DirectorySeparatorChar)));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!candidate.StartsWith(devRoot!, comparison) || !File.Exists(candidate))
            return false;
        using (var hashStream = File.OpenRead(candidate))
            etag = FormatEtag(SHA256.HashData(hashStream));
        stream = File.OpenRead(candidate);
        return true;
    }

    private static string ComputeEmbeddedEtag(Assembly assembly, string resource)
    {
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new FileNotFoundException("Embedded web asset not found.", resource);
        return FormatEtag(SHA256.HashData(stream));
    }

    private static string FormatEtag(byte[] hash) => $"\"{Convert.ToHexString(hash)}\"";

    private static string? NormalizePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return null;
        var normalized = relativePath.Replace('\\', '/').TrimStart('/');
        if (normalized.Length == 0)
            return null;
        var segments = normalized.Split('/');
        if (segments.Any(segment => segment is "" or "." or ".." || segment.Any(char.IsControl)))
            return null;
        return string.Join('/', segments);
    }

    private static FileExtensionContentTypeProvider CreateContentTypes()
    {
        var provider = new FileExtensionContentTypeProvider();
        provider.Mappings[".js"] = "text/javascript; charset=utf-8";
        provider.Mappings[".mjs"] = "text/javascript; charset=utf-8";
        provider.Mappings[".css"] = "text/css; charset=utf-8";
        provider.Mappings[".html"] = "text/html; charset=utf-8";
        provider.Mappings[".json"] = "application/json; charset=utf-8";
        provider.Mappings[".svg"] = "image/svg+xml";
        provider.Mappings[".woff2"] = "font/woff2";
        provider.Mappings[".wasm"] = "application/wasm";
        return provider;
    }
}
