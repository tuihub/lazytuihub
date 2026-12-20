using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class GamesPlugin : IApplicationPlugin
{
    internal const string Group = "games";

    public void Configure(PluginRegistration registration)
    {
        var (schemaMigration, observationsView) = GameLibrary.Schema();
        var db = registration.AddSqliteDatabase([schemaMigration], [observationsView]);
        registration.Services.AddSingleton(services => new GameLibrary(
            db,
            registration.SpaceNode,
            services.GetRequiredService<GameIdIndex>(),
            services.GetService<IWebEventBroadcaster>()
        ));
        registration.Services.AddSingleton<IGameReferenceLookup>(services =>
            services.GetRequiredService<GameLibrary>()
        );
        registration.Services.AddSingleton(GameIdIndex.Bundled);
        registration.Services.AddSingleton<GameConnections>();
        registration.Services.AddSingleton<GameCuration>();
        registration.Services.AddSingleton<PendingConnections>();
        registration.Services.AddSingleton<IEngineInstallationProbe, BuiltInEngineProbe>();
        registration.Services.AddSingleton<IInstallationScanner, DiscoveryScanner>();
        registration.Services.AddSingleton<IInstallationScanner, FolderScanner>();
        registration.DataTypes.Add("games.game");
        registration.AddCapabilities<GameOperations>(Group);
        registration.Pages.Add(
            new(
                Group,
                "Games",
                "gamepad",
                Order: 20,
                LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "游戏库" }
            )
        );
        var gamesNode = registration.SpaceNode.Child(Group);
        var connectionsNode = registration.SpaceNode.Child(GameLibrary.ConnectionsResource);
        registration.ResourceLinks.Add(new(gamesNode, Group, "/all?game={id}", "{id}"));
        registration.ResourceLinks.Add(new(gamesNode, Group, "/all"));
        registration.ResourceLinks.Add(new(connectionsNode, Group, "/connections/{id}", "{id}"));
        registration.ResourceLinks.Add(new(connectionsNode, Group, "/sources"));
        registration.MapEndpoints = endpoints => endpoints.MapGrpcService<GamesServiceEndpoint>();
        registration.Search = (services, query, _) =>
            ValueTask.FromResult(
                services.GetRequiredService<GameLibrary>().SearchWorkspaceHits(query.Text, query.Limit)
            );
        registration.RegisterNodes = (nodes, services) =>
        {
            var library = services.GetRequiredService<GameLibrary>();
            StreamNodes.Transform<GameMetadata, GameImport>(
                nodes,
                "games.prepare-import",
                Group,
                (packet, context, _) =>
                    new[]
                    {
                        new DataPacket<GameImport>(new(packet.Value, (context.Run.Input as GameRequest)?.Target)),
                    }.ToAsyncEnumerable()
            );
            nodes.RegisterOwned<GameImport, GameEntry>(
                new(
                    "games.store",
                    Group,
                    [PortDescriptor.Stream<GameImport>(StreamNodes.Input)],
                    [PortDescriptor.Stream<GameEntry>(StreamNodes.Output)],
                    ExecutionResources.PrimaryWorkspace,
                    new(library.GamesNode, AccessMode.Write)
                ),
                (packet, _, _) =>
                {
                    var entry = library.Import(packet.Value.Metadata, packet.Value.Target);
                    return Task.FromResult(
                        new DataPacket<GameEntry>(
                            entry,
                            new DataReference("games.game", entry.Id, library.CurrentSpace)
                        )
                    );
                }
            );
        };
    }
}
