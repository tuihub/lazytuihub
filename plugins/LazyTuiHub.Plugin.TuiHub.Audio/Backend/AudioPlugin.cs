using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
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
        var worksNode = registration.SpaceNode.Child(AudioStore.Collection);
        var originsNode = registration.SpaceNode.Child(AudioStore.OriginsCollection);
        RegisterDatabaseAndServices(registration);
        RegisterWorkflowNodes(registration, worksNode);
        RegisterSurface(registration, worksNode, originsNode);
    }

    private static void RegisterDatabaseAndServices(PluginRegistration registration)
    {
        var db = registration.AddSqliteDatabase([AudioSchema.Create()]);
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
            db,
            registration.SpaceNode,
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

    private static void RegisterWorkflowNodes(PluginRegistration registration, ResourceNode worksNode) =>
        registration.RegisterNodes = (nodes, services) => ConfigureAudioWorkflowNodes(nodes, services, worksNode);

    private static void ConfigureAudioWorkflowNodes(
        INodeRegistration nodes,
        IServiceProvider services,
        ResourceNode worksNode
    )
    {
        var store = services.GetRequiredService<AudioStore>();
        StreamNodes.Transform<AudioCatalogMetadata, AudioImportPayload>(
            nodes,
            "audio.prepare-import",
            Group,
            static (packet, context, _) => WrapAudioImport(packet.Value, context.Run.Input)
        );
        var storeDescriptor = new NodeDescriptor(
            "audio.store",
            Group,
            [PortDescriptor.Stream<AudioImportPayload>(StreamNodes.Input)],
            [PortDescriptor.Stream<AudioImportedEntry>(StreamNodes.Output)],
            ExecutionResources.PrimaryWorkspace,
            new(worksNode, AccessMode.Write)
        );
        nodes.RegisterOwned<AudioImportPayload, AudioImportedEntry>(storeDescriptor, (packet, _, _) =>
            CommitAudioImport(store, worksNode, packet.Value)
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
        ResourceNode worksNode,
        AudioImportPayload payload
    )
    {
        var imported = store.ImportCatalogEntry(payload.Entry, payload.WorkId);
        return Task.FromResult(
            new DataPacket<AudioImportedEntry>(
                imported,
                new DataReference("audio.work", imported.WorkId, worksNode.CurrentSpace)
            )
        );
    }

    private static void RegisterSurface(
        PluginRegistration registration,
        ResourceNode worksNode,
        ResourceNode originsNode
    )
    {
        var localized = new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "音频库" };

        registration.Pages.Add(new(Group, "Audio", Group, Order: PageOrder, LocalizedTitles: localized));
        registration.ResourceLinks.Add(new(worksNode, Group, "/all?work={id}", "{id}"));
        registration.ResourceLinks.Add(new(worksNode, Group, "/all"));
        registration.ResourceLinks.Add(new(originsNode, Group, "/origins", "{id}"));
        registration.ResourceLinks.Add(new(originsNode, Group, "/origins"));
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
