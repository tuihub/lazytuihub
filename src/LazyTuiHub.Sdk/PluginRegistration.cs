using System.Text.Json;
using LazyTuiHub.Dao;
using LazyTuiHub.Framework;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace LazyTuiHub.Sdk;

public sealed class PluginRegistration : PluginServices
{
    internal PluginRegistration(
        string id,
        JsonElement settings,
        IConfiguration configuration,
        SqliteDatabase database,
        ResourceAccess access
    )
        : base(id)
    {
        Settings = settings;
        Configuration = configuration;
        Storage = new(database, id, access);
        PluginDataDirectory = Path.Combine(database.DirectoryPath, "plugins", id);
    }

    public JsonElement Settings { get; }
    public IConfiguration Configuration { get; }
    public PluginStorage Storage { get; }
    public string PluginDataDirectory { get; }
    public IList<MigrationStep> Migrations { get; } = [];
    public IList<RepeatableMigration> RepeatableMigrations { get; } = [];
    public ISet<string> Retentions { get; } = new HashSet<string>(StringComparer.Ordinal);
    public ICollection<string> DataTypes { get; } = [];
    public ICollection<PipelineDefinition> Workflows { get; } = [];
    public ICollection<PluginTask> Tasks { get; } = [];
    public ICollection<DeclaredPage> Pages { get; } = [];
    public ICollection<AccountResourceAccess> FilesystemBrowsePermissions { get; } = [];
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
