using System.Text.Json;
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
        IPluginStorage storage,
        ResourceNode spaceNode,
        ResourceNode globalNode,
        string pluginDataDirectory,
        Func<string, bool>? hasPeer = null
    )
        : base(id)
    {
        Settings = settings;
        Configuration = configuration;
        Storage = storage;
        SpaceNode = spaceNode;
        GlobalNode = globalNode;
        PluginDataDirectory = pluginDataDirectory;
        this.hasPeer = hasPeer;
    }

    public JsonElement Settings { get; }
    public IConfiguration Configuration { get; }
    public IPluginStorage Storage { get; }
    public ResourceNode SpaceNode { get; }
    public ResourceNode GlobalNode { get; }
    public string PluginDataDirectory { get; }

    public bool HasPeer(string pluginId) => hasPeer?.Invoke(pluginId) == true;

    public ICollection<string> DataTypes { get; } = [];
    public ICollection<PipelineDefinition> Workflows { get; } = [];
    public ICollection<PluginTask> Tasks { get; } = [];
    public ICollection<DeclaredPage> Pages { get; } = [];
    public ICollection<DeclaredResourceLink> ResourceLinks { get; } = [];
    public IList<Func<IServiceProvider, IAuthProvider>> AuthProviders { get; } = [];
    public IList<Func<IServiceProvider, IPermissionProvider>> PermissionProviders { get; } = [];
    public Action<INodeRegistration, IServiceProvider>? RegisterNodes { get; set; }
    public Action<IEndpointRouteBuilder>? MapEndpoints { get; set; }
    public Func<
        IServiceProvider,
        PluginSearchQuery,
        CancellationToken,
        ValueTask<IReadOnlyList<PluginSearchHit>>
    >? Search { get; set; }

    internal List<IDisposable> Disposables { get; } = [];

    public void RegisterDisposable(IDisposable disposable)
    {
        ArgumentNullException.ThrowIfNull(disposable);
        Disposables.Add(disposable);
    }
}
