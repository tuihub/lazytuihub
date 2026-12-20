using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

internal sealed class GalleryPlugin : IApplicationPlugin
{
    internal const string Group = "gallery";

    public void Configure(PluginRegistration registration)
    {
        var db = registration.AddSqliteDatabase([GallerySchema.Create()]);
        var itemsNode = registration.SpaceNode.Child(GalleryStore.Collection);
        var originsNode = registration.SpaceNode.Child(GalleryStore.OriginsCollection);
        registration.Services.AddSingleton(_ => new GalleryThumbnailer(registration.PluginDataDirectory));
        registration.Services.AddSingleton<IGalleryImageInspector>(services =>
            services.GetRequiredService<GalleryThumbnailer>()
        );
        registration.Services.AddSingleton<IGalleryScanner>(services =>
            GalleryScanner.CreateDiscover(
                services.GetRequiredService<IGalleryImageInspector>(),
                services.GetServices<IGallerySourceProbe>()
            )
        );
        registration.Services.AddSingleton<IGalleryScanner>(services =>
            GalleryScanner.CreateArtbooks(
                services.GetRequiredService<IGalleryImageInspector>(),
                services.GetServices<IGallerySourceProbe>()
            )
        );
        registration.Services.AddSingleton<IGalleryScanner>(services =>
            GalleryScanner.CreateFolder(
                services.GetRequiredService<IGalleryImageInspector>(),
                services.GetServices<IGallerySourceProbe>()
            )
        );
        registration.Services.AddSingleton(services => new GalleryStore(
            db,
            registration.SpaceNode,
            services.GetRequiredService<GalleryThumbnailer>(),
            services.GetServices<IGalleryScanner>(),
            services.GetServices<IGalleryCatalog>(),
            services.GetServices<GalleryAccountProvider>(),
            services,
            services.GetRequiredService<HttpClient>(),
            services.GetRequiredService<IDataProtectionProvider>(),
            services.GetService<IWorkflowExecutor>(),
            services.GetService<IPluginAvailability>(),
            services.GetService<IWebEventBroadcaster>()
        ));
        registration.DataTypes.Add("gallery.item");
        registration.AddCapabilities<GalleryOperations>(Group);
        registration.Pages.Add(
            new(
                Group,
                "Gallery",
                Group,
                Order: 24,
                LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "图库" }
            )
        );
        registration.ResourceLinks.Add(new(itemsNode, Group, "/all?item={id}", "{id}"));
        registration.ResourceLinks.Add(new(itemsNode, Group, "/all"));
        registration.ResourceLinks.Add(new(originsNode, Group, "/all?origin={id}", "{id}"));
        registration.ResourceLinks.Add(new(originsNode, Group, "/origins"));
        registration.Search = (services, query, _) =>
            ValueTask.FromResult(
                services.GetRequiredService<GalleryStore>().SearchWorkspaceHits(query.Text, query.Limit)
            );
        registration.RegisterNodes = (nodes, services) => RegisterGalleryImportNodes(nodes, services, itemsNode);
        registration.MapEndpoints = endpoints =>
        {
            endpoints.MapGrpcService<GalleryServiceEndpoint>();
            GalleryMediaEndpoints.Map(endpoints);
        };
    }

    private static void RegisterGalleryImportNodes(
        INodeRegistration nodes,
        IServiceProvider services,
        ResourceNode itemsNode
    )
    {
        var store = services.GetRequiredService<GalleryStore>();
        StreamNodes.Transform<GalleryCatalogMetadata, GalleryImportPayload>(
            nodes,
            "gallery.prepare-import",
            Group,
            static (packet, context, _) =>
            {
                var targetId = context.Run.Input is GalleryImportRequest request ? request.TargetItemId : null;
                var wrapped = new DataPacket<GalleryImportPayload>(new(packet.Value, targetId));
                return SinglePacketAsync(wrapped);
            }
        );

        var storeDescriptor = new NodeDescriptor(
            "gallery.store",
            Group,
            [PortDescriptor.Stream<GalleryImportPayload>(StreamNodes.Input)],
            [PortDescriptor.Stream<GalleryImportedEntry>(StreamNodes.Output)],
            ExecutionResources.PrimaryWorkspace,
            new(itemsNode, AccessMode.Write)
        );
        nodes.RegisterOwned<GalleryImportPayload, GalleryImportedEntry>(storeDescriptor, (packet, _, _) =>
        {
            var entry = store.ImportCatalogEntry(packet.Value.Metadata, packet.Value.TargetItemId);
            var reference = new DataReference("gallery.item", entry.ItemId, itemsNode.CurrentSpace);
            return Task.FromResult(new DataPacket<GalleryImportedEntry>(entry, reference));
        });
    }

    private static IAsyncEnumerable<DataPacket<GalleryImportPayload>> SinglePacketAsync(
        DataPacket<GalleryImportPayload> packet
    ) => new[] { packet }.ToAsyncEnumerable();
}
