using System.Text.Json;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace LazyTuiHub.Sdk;

public sealed class PluginRegistration : PluginServices
{
    private readonly Func<string, bool>? hasPeer;

    internal PluginRegistration(
        string id,
        JsonElement settings,
        IConfiguration configuration,
        SqliteDatabase database,
        ResourceAccess access,
        Func<string, bool>? hasPeer = null
    )
        : base(id)
    {
        Settings = settings;
        Configuration = configuration;
        Storage = new(database, id, access);
        PluginDataDirectory = Path.Combine(database.DirectoryPath, "plugin-data", id);
        this.hasPeer = hasPeer;
    }

    public JsonElement Settings { get; }
    public IConfiguration Configuration { get; }
    public PluginStorage Storage { get; }
    public string PluginDataDirectory { get; }

    public bool HasPeer(string pluginId) => hasPeer?.Invoke(pluginId) == true;

    public IList<MigrationStep> Migrations { get; } = [];
    public IList<RepeatableMigration> RepeatableMigrations { get; } = [];
    public ISet<string> Retentions { get; } = new HashSet<string>(StringComparer.Ordinal);
    public ICollection<string> DataTypes { get; } = [];
    public ICollection<PipelineDefinition> Workflows { get; } = [];
    public ICollection<PluginTask> Tasks { get; } = [];
    public ICollection<DeclaredPage> Pages { get; } = [];
    public ICollection<DeclaredResourceLink> ResourceLinks { get; } = [];
    public ICollection<SpaceResourceAccess> FilesystemBrowsePermissions { get; } = [];
    public IList<Func<IServiceProvider, IAuthProvider>> AuthProviders { get; } = [];
    public IList<Func<IServiceProvider, IPermissionProvider>> PermissionProviders { get; } = [];
    public Action<NodeRegistration, IServiceProvider>? RegisterNodes { get; set; }
    public Action<IEndpointRouteBuilder>? MapEndpoints { get; set; }
    public Func<
        IServiceProvider,
        PluginSearchQuery,
        CancellationToken,
        ValueTask<IReadOnlyList<PluginSearchHit>>
    >? Search { get; set; }
    public PluginHooks Hooks { get; set; } = new();
}
