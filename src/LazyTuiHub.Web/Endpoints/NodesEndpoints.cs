using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace LazyTuiHub.Web.Endpoints;

internal static class NodesEndpoints
{
    private const int PeerProbeTimeoutSeconds = 3;

    public static void Map(WebApplication app) => app.MapGet("/api/web/nodes", InspectNodesAsync);

    private static Task<IResult> InspectNodesAsync(
        ResourceAccess access,
        ExecutionTopology topology,
        WorkflowRuntime workflows,
        IConfiguration configuration,
        CancellationToken token
    ) =>
        WebApiHelpers.RunAsync(async () =>
        {
            WebApiHelpers.RequireOperationsWrite(access);
            var repeatable = workflows
                .Registry.PacketOperations(PacketExecutionMode.Repeatable)
                .Order(StringComparer.Ordinal)
                .ToArray();
            var owned = workflows
                .Registry.PacketOperations(PacketExecutionMode.Owned)
                .Order(StringComparer.Ordinal)
                .ToArray();
            var configuredExports = (configuration.GetSection("Cluster:Export").Get<string[]>() ?? [])
                .Order(StringComparer.Ordinal)
                .ToArray();

            var peerReports = await Task.WhenAll(topology.Peers.Select(peer => ProbePeerAsync(peer, token)));
            var orderedPeers = peerReports
                .OrderBy(peer => peer.Id ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(peer => peer.Endpoint, StringComparer.Ordinal)
                .ToArray();

            return WebApiHelpers.Json(
                new
                {
                    primary = new
                    {
                        id = topology.Instance,
                        resources = topology.Resources.Order(StringComparer.Ordinal).ToArray(),
                        repeatableOperations = repeatable,
                        ownedOperations = owned,
                        exportedOperations = configuredExports.Length > 0
                            ? configuredExports
                            : repeatable
                                .Concat(owned)
                                .Distinct(StringComparer.Ordinal)
                                .Order(StringComparer.Ordinal)
                                .ToArray(),
                    },
                    peers = orderedPeers,
                }
            );
        });

    private static async Task<PeerStatus> ProbePeerAsync(IExecutionPeer peer, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(PeerProbeTimeoutSeconds));
        try
        {
            var inventory = await peer.InspectAsync(timeout.Token);
            var repeatable = inventory.RepeatableOperations.Order(StringComparer.Ordinal).ToArray();
            var owned = inventory.OwnedOperations.Order(StringComparer.Ordinal).ToArray();
            return new(
                peer.Endpoint,
                inventory.Instance,
                true,
                inventory.Resources.Order(StringComparer.Ordinal).ToArray(),
                repeatable,
                owned,
                repeatable.Concat(owned).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(),
                null
            );
        }
        catch (InstanceUnavailableException error)
        {
            return Offline(peer.Endpoint, error.Message);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return Offline(peer.Endpoint, "Peer probe timed out.");
        }
    }

    private static PeerStatus Offline(string endpoint, string error) =>
        new(endpoint, null, false, [], [], [], [], error);

    private sealed record PeerStatus(
        string Endpoint,
        string? Id,
        bool Online,
        string[] Resources,
        string[] RepeatableOperations,
        string[] OwnedOperations,
        string[] ExportedOperations,
        string? Error
    );
}
