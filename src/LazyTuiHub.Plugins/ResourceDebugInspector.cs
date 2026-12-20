using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugins;

public static class ResourceDebugInspector
{
    private const int SpacePagePluginKeyIndex = 2;
    private const int SpacePageMinSegments = 3;
    private const int GlobalPluginMinSegments = 2;

    [SuppressMessage(
        "Major Code Smell",
        "S3011:Reflection should not be used to increase accessibility of classes, methods, or fields",
        Justification = "Cold-path developer diagnostics inspects ResourceNode fields declared inside active plugin singletons."
    )]
    private const BindingFlags MemberFlags =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    [SuppressMessage(
        "Major Code Smell",
        "S3011:Reflection should not be used to increase accessibility of classes, methods, or fields",
        Justification = "Cold-path developer diagnostics inspects static ResourceNode fields declared inside active plugin assemblies."
    )]
    private const BindingFlags StaticMemberFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public static ResourceDebugInspection Inspect(
        string uri,
        PluginRuntime plugins,
        ResourceAccess access,
        IServiceProvider services
    )
    {
        ArgumentNullException.ThrowIfNull(plugins);
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(services);

        var parsed = ResourceUri.ParseDeepLink(uri);
        var scope = string.Equals(parsed.Authority, ResourceUri.CoreAuthority, StringComparison.Ordinal)
            ? ResourceNodeScope.Global
            : ResourceNodeScope.Space;

        var discovered = DiscoverNodes(plugins, services);
        var (matched, remaining) = FindLongestPrefixMatch(discovered, scope, parsed.PathSegments);
        var ownerPluginId = ResolveOwnerPluginId(scope, parsed.PathSegments, matched);

        var principal = access.CurrentPrincipal;
        var grants = principal.Grants();
        var covering = grants
            .Where(grant => ResourceUri.Covers(grant.Uri, parsed.CanonicalUri))
            .Select(grant => new ResourceDebugGrantMatch(grant.Uri, grant.Allow, grant.Deny))
            .ToArray();
        var effective = EvaluateEffectiveMode(principal, parsed.CanonicalUri, grants);

        _ = plugins.TryResolveResourceLink(uri, out _, out var resolvedViewPath);
        var capabilityGroups = ownerPluginId is null
            ? []
            : plugins
                .ActiveRegistrations.Where(entry =>
                    string.Equals(entry.PluginId, ownerPluginId, StringComparison.Ordinal)
                )
                .SelectMany(entry => entry.Registration.CapabilityTargets.Keys)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToArray();

        return new(
            parsed.CanonicalUri,
            parsed.Authority,
            parsed.PathSegments,
            scope,
            ownerPluginId,
            matched,
            remaining,
            effective,
            covering,
            resolvedViewPath,
            capabilityGroups
        );
    }

    public static IReadOnlyList<ReflectedResourceNodeInfo> DiscoverNodes(
        PluginRuntime plugins,
        IServiceProvider services
    )
    {
        ArgumentNullException.ThrowIfNull(plugins);
        ArgumentNullException.ThrowIfNull(services);

        var results = new Dictionary<(ResourceNodeScope Scope, string Path), ReflectedResourceNodeInfo>();
        var visitedInstances = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var scannedTypes = new HashSet<Type>();

        foreach (var (pluginId, registration, assembly) in plugins.ActiveRegistrations)
        {
            RecordNode(
                results,
                registration.SpaceNode,
                pluginId,
                nameof(PluginRegistration),
                nameof(registration.SpaceNode)
            );
            RecordNode(
                results,
                registration.GlobalNode,
                pluginId,
                nameof(PluginRegistration),
                nameof(registration.GlobalNode)
            );
            foreach (var link in registration.ResourceLinks.Where(link => link.Resource is not null))
                RecordNode(
                    results,
                    link.Resource!,
                    link.Resource!.OwnerPluginId ?? pluginId,
                    nameof(DeclaredResourceLink),
                    link.PageId
                );

            foreach (
                var descriptor in registration.Services.Where(d =>
                    !d.IsKeyedService && d.Lifetime == ServiceLifetime.Singleton
                )
            )
            {
                var instance = ResolveSingletonSafely(services, descriptor.ServiceType);
                if (instance is not null && visitedInstances.Add(instance))
                    ScanObjectMembers(results, instance, pluginId, scannedTypes);
            }

            if (assembly is not null)
                ScanAssemblyStaticNodes(results, assembly, pluginId, scannedTypes);
        }

        return results
            .Values.OrderBy(item => item.Scope)
            .ThenBy(item => item.TemplatePath, StringComparer.Ordinal)
            .ToArray();
    }

    private static (ReflectedResourceNodeInfo? Match, IReadOnlyList<string> Remaining) FindLongestPrefixMatch(
        IReadOnlyList<ReflectedResourceNodeInfo> nodes,
        ResourceNodeScope scope,
        IReadOnlyList<string> targetSegments
    )
    {
        ReflectedResourceNodeInfo? best = null;
        var bestDepth = -1;

        foreach (var candidate in nodes)
        {
            if (candidate.Scope != scope)
                continue;
            var parts = candidate.TemplatePath.Length == 0 ? [] : candidate.TemplatePath.Split('/');
            if (parts.Length > targetSegments.Count || parts.Length <= bestDepth)
                continue;
            if (!PrefixMatches(parts, targetSegments))
                continue;
            best = candidate;
            bestDepth = parts.Length;
        }

        if (best is null)
            return (null, targetSegments);
        return (best, bestDepth == targetSegments.Count ? [] : targetSegments.Skip(bestDepth).ToArray());
    }

    private static bool PrefixMatches(string[] prefix, IReadOnlyList<string> target)
    {
        for (var i = 0; i < prefix.Length; i++)
        {
            if (!string.Equals(prefix[i], target[i], StringComparison.Ordinal))
                return false;
        }
        return true;
    }

    private static string? ResolveOwnerPluginId(
        ResourceNodeScope scope,
        IReadOnlyList<string> segments,
        ReflectedResourceNodeInfo? matched
    )
    {
        if (matched?.OwnerPluginId is { } matchedOwner)
            return matchedOwner;
        if (scope == ResourceNodeScope.Space)
        {
            if (segments.Count >= 1 && ResourceUri.IsPluginKey(segments[0]))
                return ResourceUri.PluginIdFromKey(segments[0]);
            if (
                segments.Count >= SpacePageMinSegments
                && string.Equals(segments[0], ResourceUri.CoreAuthority, StringComparison.Ordinal)
                && string.Equals(segments[1], "pages", StringComparison.Ordinal)
                && ResourceUri.IsPluginKey(segments[SpacePagePluginKeyIndex])
            )
                return ResourceUri.PluginIdFromKey(segments[SpacePagePluginKeyIndex]);
        }
        else if (
            segments.Count >= GlobalPluginMinSegments
            && string.Equals(segments[0], "plugins", StringComparison.Ordinal)
            && ResourceUri.IsPluginKey(segments[1])
        )
        {
            return ResourceUri.PluginIdFromKey(segments[1]);
        }
        return null;
    }

    private static AccessMode EvaluateEffectiveMode(
        AccessPrincipal principal,
        string uri,
        IReadOnlyList<UriGrant> grants
    )
    {
        var allowed = AccessMode.None;
        var denied = AccessMode.None;
        foreach (var grant in grants)
        {
            if (!ResourceUri.Covers(grant.Uri, uri))
                continue;
            allowed |= grant.Allow;
            denied |= grant.Deny;
        }
        return (allowed & ~denied) & principal.MaxMode;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Cold-path reflection debugging ignores DI services that cannot be resolved in the current scope."
    )]
    private static object? ResolveSingletonSafely(IServiceProvider services, Type serviceType)
    {
        try
        {
            return services.GetService(serviceType);
        }
        catch
        {
            return null;
        }
    }

    private static void ScanObjectMembers(
        Dictionary<(ResourceNodeScope Scope, string Path), ReflectedResourceNodeInfo> results,
        object instance,
        string pluginId,
        HashSet<Type> scannedTypes
    )
    {
        var type = instance.GetType();
        if (type.IsPrimitive || type == typeof(string))
            return;
        scannedTypes.Add(type);
        ScanFields(results, type, instance, pluginId, MemberFlags);
        ScanProperties(results, type, instance, pluginId);
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Cold-path reflection debugging safely skips fields whose values cannot be read."
    )]
    private static void ScanFields(
        Dictionary<(ResourceNodeScope Scope, string Path), ReflectedResourceNodeInfo> results,
        Type type,
        object? instance,
        string pluginId,
        BindingFlags flags
    )
    {
        foreach (var field in type.GetFields(flags).Where(item => item.FieldType == typeof(ResourceNode)))
        {
            try
            {
                if (field.GetValue(field.IsStatic ? null : instance) is ResourceNode node)
                    RecordNode(results, node, node.OwnerPluginId ?? pluginId, type.Name, field.Name);
            }
            catch
            {
                // Ignore inaccessible or throwing debug member.
            }
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Cold-path reflection debugging safely skips property getters that throw."
    )]
    private static void ScanProperties(
        Dictionary<(ResourceNodeScope Scope, string Path), ReflectedResourceNodeInfo> results,
        Type type,
        object instance,
        string pluginId
    )
    {
        foreach (
            var property in type.GetProperties(MemberFlags)
                .Where(item => item.PropertyType == typeof(ResourceNode) && item.GetIndexParameters().Length == 0)
        )
        {
            var getter = property.GetGetMethod(nonPublic: true);
            if (getter is null)
                continue;
            try
            {
                if (getter.Invoke(getter.IsStatic ? null : instance, null) is ResourceNode node)
                    RecordNode(results, node, node.OwnerPluginId ?? pluginId, type.Name, property.Name);
            }
            catch
            {
                // Ignore inaccessible or throwing debug property.
            }
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Cold-path reflection debugging safely skips unloadable types or throwing static initializers."
    )]
    private static void ScanAssemblyStaticNodes(
        Dictionary<(ResourceNodeScope Scope, string Path), ReflectedResourceNodeInfo> results,
        Assembly assembly,
        string pluginId,
        HashSet<Type> scannedTypes
    )
    {
        Type[] types;
        try
        {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            types = ex.Types.Where(item => item is not null).Cast<Type>().ToArray();
        }
        catch
        {
            return;
        }

        foreach (var type in types.Where(t => !t.IsGenericTypeDefinition && scannedTypes.Add(t)))
            ScanFields(results, type, instance: null, pluginId, StaticMemberFlags);
    }

    private static void RecordNode(
        Dictionary<(ResourceNodeScope Scope, string Path), ReflectedResourceNodeInfo> results,
        ResourceNode node,
        string? ownerPluginId,
        string sourceType,
        string memberName
    )
    {
        var path = string.Join('/', node.TemplateSegments());
        var key = (node.Scope, path);
        // Prefer more concrete plugin service declarations over the generic PluginRegistration root metadata.
        if (
            !results.TryGetValue(key, out var existing)
            || string.Equals(existing.SourceType, nameof(PluginRegistration), StringComparison.Ordinal)
        )
            results[key] = new(path, node.Scope, ownerPluginId, sourceType, memberName);
    }
}
