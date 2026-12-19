using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal sealed class AudioPlugin : IApplicationPlugin
{
    internal const string Group = "audio";
    private const int PageOrder = 26;

    public void Configure(PluginRegistration registration)
    {
        RegisterDatabaseAndServices(registration);
        RegisterWorkflowNodes(registration);
        RegisterSurface(registration);
    }

    private static void RegisterDatabaseAndServices(PluginRegistration registration)
    {
        registration.Migrations.Add(AudioSchema.Create(registration.Storage.Db));
        registration.DataTypes.Add("audio.work");

        registration.Services.AddSingleton(_ => new AudioFileInspector(registration.PluginDataDirectory));
        registration.Services.AddSingleton<IAudioFileInspector>(sp => sp.GetRequiredService<AudioFileInspector>());
        registration.Services.AddSingleton<IAudioScanner>(sp =>
            AudioWorkScanner.CreateDiscover(
                sp.GetRequiredService<IAudioFileInspector>(),
                sp.GetServices<IAudioWorkProbe>()
            )
        );
        registration.Services.AddSingleton<IAudioScanner>(sp =>
            AudioWorkScanner.CreateFolders(
                sp.GetRequiredService<IAudioFileInspector>(),
                sp.GetServices<IAudioWorkProbe>()
            )
        );
        registration.Services.AddSingleton(sp => new AudioStore(
            registration.Storage.Db,
            sp.GetServices<IAudioScanner>(),
            sp.GetServices<IAudioCatalog>(),
            sp.GetServices<AudioAccountProvider>(),
            sp,
            sp.GetRequiredService<HttpClient>(),
            sp.GetRequiredService<IDataProtectionProvider>(),
            sp.GetService<IWorkflowExecutor>(),
            sp.GetService<IPluginAvailability>(),
            sp.GetService<IWebEventBroadcaster>()
        ));
    }

    private static readonly NodeDescriptor StoreNodeDescriptor = new(
        "audio.store",
        Group,
        [PortDescriptor.Stream<AudioImportPayload>(StreamNodes.Input)],
        [PortDescriptor.Stream<AudioImportedEntry>(StreamNodes.Output)],
        ExecutionTopology.PrimaryWorkspace,
        new(PluginProject.Id, AudioStore.Collection, AccessMode.Write)
    );

    private static void RegisterWorkflowNodes(PluginRegistration registration) =>
        registration.RegisterNodes = ConfigureAudioWorkflowNodes;

    private static void ConfigureAudioWorkflowNodes(NodeRegistration nodes, IServiceProvider services)
    {
        var store = services.GetRequiredService<AudioStore>();
        var access = services.GetRequiredService<ResourceAccess>();
        StreamNodes.Transform<AudioCatalogMetadata, AudioImportPayload>(
            nodes,
            "audio.prepare-import",
            Group,
            static (packet, context, _) => WrapAudioImport(packet.Value, context.Run.Input)
        );
        nodes.RegisterOwned<AudioImportPayload, AudioImportedEntry>(StoreNodeDescriptor, (packet, _, _) =>
            CommitAudioImport(store, access, packet.Value)
        );
    }

    private static IAsyncEnumerable<DataPacket<AudioImportPayload>> WrapAudioImport(
        AudioCatalogMetadata entry,
        object? runInput
    )
    {
        var targetWorkId = runInput is AudioImportRequest req ? req.WorkId : null;
        return new DataPacket<AudioImportPayload>[] { new(new(entry, targetWorkId)) }.ToAsyncEnumerable();
    }

    private static Task<DataPacket<AudioImportedEntry>> CommitAudioImport(
        AudioStore store,
        ResourceAccess access,
        AudioImportPayload payload
    )
    {
        var imported = store.ImportCatalogEntry(payload.Entry, payload.WorkId);
        return Task.FromResult(
            new DataPacket<AudioImportedEntry>(imported, new DataReference("audio.work", imported.WorkId, access.Space))
        );
    }

    private static void RegisterSurface(PluginRegistration registration)
    {
        var readGrant = new SpaceResourceAccess(PluginProject.Id, AudioStore.Collection, AccessMode.Read);
        var browseGrant = new SpaceResourceAccess(
            PluginProject.Id,
            AudioStore.OriginsCollection,
            AccessMode.Read | AccessMode.Write
        );
        var localized = new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "音频库" };

        registration.FilesystemBrowsePermissions.Add(browseGrant);
        registration.Pages.Add(new(Group, "Audio", Group, readGrant, Order: PageOrder, LocalizedTitles: localized));
        var audioKey = ResourceUri.PluginKey(PluginProject.Id);
        registration.ResourceLinks.Add(new(audioKey, "works/{id}", Group, "/all?work={id}"));
        registration.ResourceLinks.Add(new(audioKey, "works", Group, "/all"));
        registration.ResourceLinks.Add(new(audioKey, "origins/{id}", Group, "/origins"));
        registration.ResourceLinks.Add(new(audioKey, "origins", Group, "/origins"));
        registration.AddCapabilities<AudioOperations>(Group);
        registration.MapEndpoints = MapAudioRoutes;
        registration.Search = HandleWorkspaceSearch;
    }

    private static void MapAudioRoutes(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder routes)
    {
        AudioMediaEndpoints.Map(routes);
        routes.MapGrpcService<AudioServiceEndpoint>();
    }

    private static ValueTask<IReadOnlyList<PluginSearchHit>> HandleWorkspaceSearch(
        IServiceProvider services,
        PluginSearchQuery query,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();
        return ValueTask.FromResult(
            services.GetRequiredService<AudioStore>().SearchWorkspaceHits(query.Text, query.Limit)
        );
    }
}
