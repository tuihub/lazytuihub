using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugins;

public sealed partial class PluginRuntime : IDisposable, IPluginAvailability
{
    private const string Present = "present";
    private const string Blocked = "blocked";
    private const int DefaultSearchLimit = 8;
    private const int MaxSearchLimit = 25;
    private readonly PluginCatalog catalog;
    private readonly Dictionary<string, CapabilityGroup> capabilities = new(StringComparer.Ordinal);
    private readonly IReadOnlyCollection<string> hostGroups;
    public IEnumerable<CapabilityGroup> Capabilities => capabilities.Values;
    private readonly PluginAssemblies assemblies;
    private readonly Dictionary<string, Assembly> pluginAssemblies = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PluginView> observations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PluginRegistration> configured = new(StringComparer.Ordinal);
    private readonly HashSet<string> active = new(StringComparer.Ordinal);
    private readonly IConfiguration configuration;
    private readonly ResourceAccess access;
    private readonly SqliteDatabase workspace;
    private readonly bool hadExistingMigrationsAtStartup;
    private bool preMigrateBackupTaken;
    public SchemaMigrator Migrator { get; }
    public RetentionRuntime Retention { get; }
    public PluginTaskRunner Tasks { get; }
    private readonly PluginSource[] sources;
    private readonly string primaryDirectory;
    private readonly Dictionary<string, string> pluginPaths = new(StringComparer.Ordinal);
    private readonly List<string> warnings = [];
    public WorkflowRuntime Workflows { get; }
    public string? DiscoveryError { get; private set; }
    public IReadOnlyList<string> Warnings => warnings;

    public PluginRuntime(
        SqliteDatabase database,
        IConfiguration configuration,
        string directory,
        ResourceAccess? resourceAccess = null,
        IReadOnlyCollection<string>? hostGroups = null,
        HostMigrationState? hostMigrationState = null
    )
        : this(
            database,
            configuration,
            [new PluginSource(directory, Optional: false)],
            resourceAccess,
            hostGroups,
            hostMigrationState
        ) { }

    public PluginRuntime(
        SqliteDatabase database,
        IConfiguration configuration,
        IReadOnlyList<PluginSource> sources,
        ResourceAccess? resourceAccess = null,
        IReadOnlyCollection<string>? hostGroups = null,
        HostMigrationState? hostMigrationState = null
    )
    {
        if (sources.Count == 0)
            throw new ArgumentException("At least one plugin source is required.", nameof(sources));
        this.hostGroups = hostGroups ?? [];
        this.configuration = configuration;
        this.sources = sources
            .Select(source => source with { Directory = Path.GetFullPath(source.Directory) })
            .ToArray();
        primaryDirectory = this.sources[0].Directory;
        workspace = database;
        Migrator = new(database);
        var migrationState = hostMigrationState ?? HostMigrations.Apply(database, Migrator);
        hadExistingMigrationsAtStartup = migrationState.HadExistingMigrations;
        preMigrateBackupTaken = migrationState.BackupTaken;
        catalog = new(database);
        Retention = new(database);
        access = resourceAccess ?? new(singleSpace: true);
        Workflows = new(RetainedOwner, access);
        Tasks = new(this);
        assemblies = new();
    }

    public void Configure(IServiceCollection services) => Configure(services, ReadManifest());

    internal void Configure(IServiceCollection services, IReadOnlyList<PluginSpec> specs) =>
        Configure(services, specs.Select(spec => new DiscoveredPlugin(spec, primaryDirectory)).ToArray());

    private void Configure(IServiceCollection services, IReadOnlyList<DiscoveredPlugin> discovered)
    {
        services.AddSingleton(access);
        services.AddSingleton<IResourceAccess>(access);
        services.AddSingleton<IPluginAvailability>(this);
        services.AddSingleton<IRetentionCleanup>(Retention);
        foreach (var item in discovered)
        {
            pluginPaths[item.Spec.Id] = item.AssemblyPath;
            catalog.Observe(item.Spec, File.Exists(item.AssemblyPath));
        }
        assemblies.Discover(discovered);
        var records = catalog.Read();
        foreach (var record in records)
            observations.Add(record.Spec.Id, new(record, "missing", "inactive", "No current entry declaration."));

        var candidates = new List<PluginSpec>();
        var prefixes = new Dictionary<string, string>(StringComparer.Ordinal);
        PluginSpec? maintenance = null;
        foreach (var item in discovered)
        {
            var spec = item.Spec;
            var path = item.AssemblyPath;
            if (!File.Exists(path))
            {
                Observe(spec.Id, "missing", "inactive", $"Missing assembly: {path}");
                continue;
            }
            if (!TryClaimTablePrefix(spec.Id, prefixes, out var collisionReason))
            {
                Observe(spec.Id, Present, Blocked, collisionReason);
                continue;
            }
            if (observations[spec.Id].Saved.Enabled || spec.Required)
                candidates.Add(spec);
            else if (IsMaintenanceTarget(spec.Id))
                maintenance = spec;
            else
                Observe(spec.Id, Present, "disabled", null);
        }

        PluginLoadPlan.Configure(
            candidates,
            (spec, peers) => ConfigurePlugin(spec, services, peers),
            (spec, reason) => Observe(spec.Id, Present, Blocked, reason)
        );
        if (maintenance is not null)
        {
            var problems = maintenance
                .Problems(id => configured.ContainsKey(id) ? observations[id].Saved.Spec : null)
                .ToArray();
            if (problems.Length > 0)
                Observe(maintenance.Id, Present, Blocked, string.Join(Environment.NewLine, problems));
            else
                ConfigurePlugin(maintenance, services, configured.Keys.ToHashSet(StringComparer.Ordinal));
        }
    }

    private static bool TryClaimTablePrefix(
        string pluginId,
        Dictionary<string, string> prefixes,
        [NotNullWhen(false)] out string? reason
    )
    {
        try
        {
            var prefix = DaoIdentifiers.TablePrefix(pluginId);
            if (prefixes.TryGetValue(prefix, out var owner))
            {
                reason = $"DAO table prefix '{prefix}' collides with plugin '{owner}'.";
                return false;
            }
            prefixes.Add(prefix, pluginId);
            reason = null;
            return true;
        }
        catch (ArgumentException error)
        {
            reason = error.Message;
            return false;
        }
    }

    private IReadOnlyList<DiscoveredPlugin> ReadManifest()
    {
        var problems = new List<string>();
        var discovered = PluginManifest.ReadAll(sources, problems.Add, warnings.Add);
        if (problems.Count != 0)
            DiscoveryError = string.Join(Environment.NewLine, problems);
        return discovered;
    }

    private bool ConfigurePlugin(PluginSpec spec, IServiceCollection services, IReadOnlySet<string>? peers = null)
    {
        var record = observations[spec.Id].Saved;
        var path = pluginPaths[spec.Id];
        try
        {
            var registration = new PluginRegistration(
                spec.Id,
                record.Settings,
                configuration,
                new PluginStorage(workspace, spec.Id, access),
                Path.Combine(workspace.DirectoryPath, "plugin-data", spec.Id),
                peerId => peers?.Contains(peerId) == true
            );
            var assembly = assemblies.LoadAssembly(path);
            if (spec.EntryPoints.Server is { } server)
                assemblies.Load<IApplicationPlugin>(path, server).Configure(registration);
            ValidateServiceRegistrations(spec.Id, registration.Services);
            catalog.Contributions(registration);
            foreach (var service in registration.Services)
                services.Add(service);
            pluginAssemblies[spec.Id] = assembly;
            configured.Add(spec.Id, registration);
            Observe(spec.Id, Present, "configured", null);
            return true;
        }
        catch (Exception error)
        {
            Observe(spec.Id, "load-failed", "failed", error.GetBaseException().Message);
            return false;
        }
    }

    public void Activate(IServiceProvider services, IEndpointRouteBuilder? routes = null)
    {
        if (warnings.Count > 0 && services.GetService<ILogger<PluginRuntime>>() is { } logger)
        {
            foreach (var warning in warnings)
                LogOverrideWarning(logger, warning);
        }
        if (services.GetService<ExecutionTopology>() is { } topology)
            Workflows.PlaceOn(topology);
        var pending = configured.Keys.ToHashSet(StringComparer.Ordinal);
        EnsurePreMigrateBackup(pending);
        while (pending.Count > 0)
        {
            if (ActivateReady(services, routes, pending))
                continue;
            foreach (var id in pending)
                Observe(
                    id,
                    Present,
                    Blocked,
                    string.Join(
                        Environment.NewLine,
                        observations[id]
                            .Saved.Spec.RequiredIds.Where(dependency => !active.Contains(dependency))
                            .Select(dependency => $"Required plugin '{dependency}' is not active.")
                    )
                );
            break;
        }
        foreach (var id in active)
        {
            foreach (var workflow in configured[id].Workflows)
                Workflows.Register(workflow, replace: false, defaultPluginId: id);
        }
    }

    private void EnsurePreMigrateBackup(HashSet<string> pending)
    {
        if (preMigrateBackupTaken || !hadExistingMigrationsAtStartup)
            return;
        foreach (var id in pending)
        {
            var saved = observations[id].Saved;
            if (!saved.Enabled && !saved.Spec.Required)
                continue;
            var registration = configured[id];
            if (Migrator.HasPending(id, registration.Migrations.ToArray(), registration.RepeatableMigrations.ToArray()))
            {
                workspace.BackupTo(workspace.PreMigrateBackupPath);
                preMigrateBackupTaken = true;
                return;
            }
        }
    }

    private bool ActivateReady(IServiceProvider services, IEndpointRouteBuilder? routes, HashSet<string> pending)
    {
        var progressed = false;
        foreach (var id in pending.ToArray())
        {
            if (!TryActivate(id, services, routes, pending))
                continue;
            pending.Remove(id);
            progressed = true;
        }
        return progressed;
    }

    private bool TryActivate(
        string id,
        IServiceProvider services,
        IEndpointRouteBuilder? routes,
        HashSet<string> pending
    )
    {
        var registration = configured[id];
        var dependencies = observations[id].Saved.Spec.RequiredIds.ToArray();
        if (dependencies.Any(pending.Contains))
            return false;
        var missing = dependencies.Where(dependency => !active.Contains(dependency)).ToArray();
        if (missing.Length > 0)
        {
            Observe(id, Present, Blocked, $"Required plugins failed activation: {string.Join(", ", missing)}");
            return true;
        }
        if (!observations[id].Saved.Enabled && !observations[id].Saved.Spec.Required)
        {
            Observe(id, Present, "maintenance", null);
            return true;
        }
        try
        {
            ActivatePlugin(registration, services, routes);
        }
        catch (SchemaCompatibilityException error)
        {
            Observe(id, Present, Blocked, error.Message);
        }
        catch (Exception error)
        {
            Observe(id, Present, "failed", error.GetBaseException().Message);
        }
        return true;
    }

    private void ActivatePlugin(
        PluginRegistration registration,
        IServiceProvider services,
        IEndpointRouteBuilder? routes
    )
    {
        var id = registration.Id;
        Migrator.Migrate(id, registration.Migrations.ToArray(), registration.RepeatableMigrations.ToArray());
        var nodes = new NodeRegistry();
        registration.RegisterNodes?.Invoke(nodes.Registration, services);
        var endpoints = routes is null ? null : new PluginEndpoints(routes, id);
        if (endpoints is not null)
            registration.MapEndpoints?.Invoke(endpoints);
        ValidateContributions(registration, nodes, registration.CapabilityTargets.Keys);
        var groups = registration
            .CapabilityTargets.Select(entry =>
                CapabilityGroup.For(entry.Key, entry.Value.TargetType, () => entry.Value.Resolve(services))
            )
            .ToArray();
        Workflows.Register(id, nodes);
        Retention.Observe(registration);
        catalog.Declare(id, Declaration(registration, nodes));
        endpoints?.Commit();
        foreach (var group in groups)
            capabilities.Add(group.Name, group);
        active.Add(id);
        Observe(id, Present, "active", null);
    }

    private void ValidateContributions(
        PluginRegistration registration,
        NodeRegistry nodes,
        IEnumerable<string> commands
    )
    {
        _ = registration.Tasks.ToDictionary(task => task.Id, StringComparer.Ordinal);
        var pageIds = registration
            .Pages.ToDictionary(page => page.Id, StringComparer.Ordinal)
            .Keys.ToHashSet(StringComparer.Ordinal);
        if (registration.Pages.Any(page => string.Equals(page.Id, "assets", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Plugin page id 'assets' is reserved.");
        foreach (var page in registration.Pages)
        {
            if (page.RequiredReadResource is { } required)
                ValidateOwnedResourceAccess(registration.Id, required, $"page '{page.Id}'");
        }
        foreach (var permission in registration.FilesystemBrowsePermissions)
            ValidateOwnedResourceAccess(registration.Id, permission, "filesystem browse permission");
        foreach (var node in nodes.Descriptors)
        {
            if (node.DataAccess is { } dataAccess)
                ValidateOwnedResourceAccess(registration.Id, dataAccess, $"node '{node.Type}'");
        }
        foreach (var link in registration.ResourceLinks)
            ResourceLinkResolver.ValidateDeclaredLink(registration.Id, link, pageIds);
        foreach (var collection in registration.Retentions)
            DaoIdentifiers.ValidateLogicalName(collection, nameof(registration));
        var duplicate = capabilities
            .Keys.Concat(hostGroups)
            .Intersect(commands, StringComparer.Ordinal)
            .FirstOrDefault();
        if (duplicate is not null)
            throw new InvalidOperationException($"Command already registered: {duplicate}.");
    }

    private static void ValidateOwnedResourceAccess(
        string ownerPluginId,
        SpaceResourceAccess accessSpec,
        string context
    )
    {
        if (!string.Equals(accessSpec.Plugin, ownerPluginId, StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"Plugin '{ownerPluginId}' cannot declare {context} resource access for foreign plugin '{accessSpec.Plugin}'."
            );
        _ = ResourceUri.Canonical(accessSpec.UriFor(ResourceAccess.LocalSpace));
    }

    private static PluginDeclaration Declaration(PluginRegistration registration, NodeRegistry nodes) =>
        new(
            nodes
                .Descriptors.Select(node => new DeclaredNode(
                    node.Type,
                    node.Module,
                    node.Inputs.Select(DescribePort).ToArray(),
                    node.Outputs.Select(DescribePort).ToArray(),
                    node.RequiredResource
                ))
                .ToArray(),
            registration.DataTypes.ToArray(),
            registration.CapabilityTargets.Keys.ToArray(),
            registration.Tasks.Select(task => new DeclaredTask(task.Id, task.Workflows.ToArray())).ToArray(),
            registration.Hooks.Cleanup is not null,
            registration.Hooks.Uninstall is not null
        )
        {
            Pages = registration.Pages.ToArray(),
            ResourceLinks = registration.ResourceLinks.ToArray(),
        };

    private static DeclaredPort DescribePort(PortDescriptor port) =>
        new(port.Name, port.DataType.FullName ?? port.DataType.Name, port.Delivery.ToString());

    public IReadOnlyList<PluginView> List() =>
        catalog
            .Read()
            .Select(record =>
                observations.TryGetValue(record.Spec.Id, out var current)
                    ? current with
                    {
                        Saved = record,
                    }
                    : new PluginView(record, "missing", "inactive", "No current implementation.")
            )
            .ToArray();

    public IEnumerable<(string Owner, DeclaredPage Page)> ActivePages =>
        active.Order(StringComparer.Ordinal).SelectMany(id => configured[id].Pages.Select(page => (id, page)));

    public IEnumerable<(string ViewerPluginId, DeclaredResourceLink Link)> ActiveResourceLinks =>
        active.Order(StringComparer.Ordinal).SelectMany(id => configured[id].ResourceLinks.Select(link => (id, link)));

    public bool TryResolveResourceLink(
        string uri,
        [NotNullWhen(true)] out ParsedResourceLink? parsed,
        [NotNullWhen(true)] out string? viewPath
    ) =>
        ResourceLinkResolver.TryResolve(
            uri,
            ActiveResourceLinks.ToArray(),
            ActivePages.ToArray(),
            out parsed,
            out viewPath
        );

    public bool IsActive(string id) => active.Contains(id);

    public bool TryGetActiveAssembly(string pluginId, [NotNullWhen(true)] out Assembly? assembly)
    {
        if (IsActive(pluginId) && pluginAssemblies.TryGetValue(pluginId, out assembly))
            return true;
        assembly = null;
        return false;
    }

    public bool AllowsFilesystemBrowse(ResourceAccess resourceAccess) =>
        !resourceAccess.IsExplicitlyDenied(ResourceUri.SystemControl("filesystem"), AccessMode.Read)
        && active.Any(id =>
            configured[id]
                .FilesystemBrowsePermissions.Any(permission =>
                    resourceAccess.Allows(permission.UriFor(resourceAccess.Space), permission.Mode)
                )
        );

    public IReadOnlyList<IAuthProvider> ResolveActiveAuthProviders(IServiceProvider services)
    {
        var providers = new List<IAuthProvider>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in active.Order(StringComparer.Ordinal))
        {
            foreach (var factory in configured[id].AuthProviders)
            {
                var provider = factory(services);
                if (string.IsNullOrWhiteSpace(provider.Id) || !seen.Add(provider.Id))
                    throw new InvalidOperationException(
                        $"Plugin '{id}' registered an invalid or duplicate auth provider ID '{provider.Id}'."
                    );
                providers.Add(provider);
            }
        }
        return providers;
    }

    public IReadOnlyList<IPermissionProvider> ResolveActivePermissionProviders(IServiceProvider services)
    {
        var providers = new List<IPermissionProvider>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in active.Order(StringComparer.Ordinal))
        {
            foreach (var factory in configured[id].PermissionProviders)
            {
                var provider = factory(services);
                if (string.IsNullOrWhiteSpace(provider.Id) || !seen.Add(provider.Id))
                    throw new InvalidOperationException(
                        $"Plugin '{id}' registered an invalid or duplicate permission provider ID '{provider.Id}'."
                    );
                providers.Add(provider);
            }
        }
        return providers;
    }

    public async Task<IReadOnlyList<(string PluginId, PluginSearchHit Hit, string TargetPath)>> SearchAsync(
        string query,
        int limitPerPlugin,
        IServiceProvider services,
        CancellationToken token
    )
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0)
            return [];
        var clampedLimit = limitPerPlugin <= 0 ? DefaultSearchLimit : Math.Min(limitPerPlugin, MaxSearchLimit);
        var currentSpace = access.Space;
        var activeLinks = ActiveResourceLinks.ToArray();
        var activePages = ActivePages.ToArray();
        var searchQuery = new PluginSearchQuery(trimmed, clampedLimit, this);
        var results = new List<(string PluginId, PluginSearchHit Hit, string TargetPath)>();
        foreach (var id in active.Order(StringComparer.Ordinal))
        {
            if (configured[id].Search is not { } provider)
                continue;
            token.ThrowIfCancellationRequested();
            IReadOnlyList<PluginSearchHit> hits;
            try
            {
                hits = await provider(services, searchQuery, token);
            }
            catch (Exception error) when (error is AccessDeniedException or KeyNotFoundException)
            {
                continue;
            }
            CollectResolvedSearchHits(id, hits, currentSpace, clampedLimit, activeLinks, activePages, results);
        }
        return results;
    }

    private static void CollectResolvedSearchHits(
        string pluginId,
        IReadOnlyList<PluginSearchHit> hits,
        string currentSpace,
        int limit,
        IReadOnlyList<(string ViewerPluginId, DeclaredResourceLink Link)> activeLinks,
        IReadOnlyList<(string OwnerPluginId, DeclaredPage Page)> activePages,
        List<(string PluginId, PluginSearchHit Hit, string TargetPath)> results
    )
    {
        var added = 0;
        foreach (var hit in hits)
        {
            if (added >= limit)
                break;
            if (string.IsNullOrWhiteSpace(hit.Title) || string.IsNullOrWhiteSpace(hit.ResourceUri))
                continue;
            if (
                !ResourceLinkResolver.TryResolve(
                    hit.ResourceUri,
                    activeLinks,
                    activePages,
                    out var parsed,
                    out var targetPath
                )
            )
                continue;
            if (
                !string.Equals(parsed.Authority, currentSpace, StringComparison.Ordinal)
                || !targetPath.StartsWith("/plugins/", StringComparison.Ordinal)
            )
                continue;
            results.Add((pluginId, hit, targetPath));
            added++;
        }
    }

    internal IEnumerable<(string PluginId, PluginTask Task)> ActiveTasks =>
        active.SelectMany(id => configured[id].Tasks.Select(task => (id, task)));

    internal PluginTask GetActiveTask(string pluginId, string taskId) =>
        configured[pluginId].Tasks.Single(item => string.Equals(item.Id, taskId, StringComparison.Ordinal));

    private static void ValidateServiceRegistrations(string pluginId, IServiceCollection registrations)
    {
        foreach (var service in registrations)
        {
            if (
                !service.IsKeyedService
                && (service.ServiceType == typeof(HttpClient) || service.ServiceType == typeof(HttpMessageHandler))
            )
                throw new InvalidOperationException(
                    $"Plugin '{pluginId}' must register {service.ServiceType.Name} as a keyed service (for example keyed by PluginProject.Id)."
                );
        }
    }

    public void SetEnabled(string id, bool enabled) => catalog.SetEnabled(id, enabled);

    public void SetSettings(string id, JsonElement settings) => catalog.SetSettings(id, settings);

    public string UnavailableGroup(string name)
    {
        var owner = List().FirstOrDefault(p => p.Saved.Declaration.Commands.Contains(name, StringComparer.Ordinal));
        return owner is null
            ? $"Unknown operation group '{name}'."
            : $"Group '{name}' is unavailable; plugin '{owner.Saved.Spec.Id}': {owner.Reason}";
    }

    public async Task InvokeHookAsync(string id, string operation, IServiceProvider services, CancellationToken token)
    {
        if (string.Equals(operation, "uninstall", StringComparison.Ordinal))
        {
            await InvokeUninstallAsync(id, services, token);
            return;
        }
        if (!string.Equals(operation, "cleanup", StringComparison.Ordinal))
            throw new ArgumentException("Choose cleanup or uninstall.", nameof(operation));

        if (
            !configured.TryGetValue(id, out var registration)
            || (
                !active.Contains(id)
                && !string.Equals(observations[id].Activation, "maintenance", StringComparison.Ordinal)
            )
        )
            throw new InvalidOperationException($"Plugin '{id}' has no available implementation for its hook.");
        if (registration.Hooks.Cleanup is null)
            throw new InvalidOperationException($"Plugin '{id}' does not provide a cleanup hook.");
        await registration.Hooks.Cleanup(services, token);
    }

    private async Task InvokeUninstallAsync(string id, IServiceProvider services, CancellationToken token)
    {
        if (!observations.TryGetValue(id, out var view))
            throw new KeyNotFoundException($"Unknown plugin '{id}'.");
        if (view.Saved.Spec.Required)
            throw new InvalidOperationException($"Core plugin '{id}' cannot be uninstalled.");

        var isExecutable =
            configured.TryGetValue(id, out var registration)
            && (active.Contains(id) || string.Equals(view.Activation, "maintenance", StringComparison.Ordinal));
        if (isExecutable)
        {
            if (registration!.Hooks.Uninstall is { } customHook)
                await customHook(services, token);
        }
        else if (
            view.Saved.Declaration.HasUninstall && string.Equals(view.Availability, Present, StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                $"Plugin '{id}' declares a custom uninstall hook and must be active or in maintenance mode to uninstall."
            );
        }

        Migrator.PurgeOwner(id);
    }

    private bool IsMaintenanceTarget(string id) =>
        string.Equals(configuration["command"], "plugins", StringComparison.Ordinal)
        && configuration["action"] is "cleanup" or "uninstall"
        && string.Equals(configuration["plugin"], id, StringComparison.Ordinal);

    private string? RetainedOwner(string type) =>
        catalog
            .Read()
            .FirstOrDefault(record =>
                record.Declaration.Nodes.Any(node => string.Equals(node.Type, type, StringComparison.Ordinal))
            )
            ?.Spec.Id;

    private void Observe(string id, string availability, string activation, string? reason) =>
        observations[id] = new(observations[id].Saved, availability, activation, reason);

    public void Dispose()
    {
        assemblies.Dispose();
        workspace.Dispose();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Warning}")]
    private static partial void LogOverrideWarning(ILogger logger, string warning);
}
