using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public sealed class ExecutionTopology
{
    public const string PrimaryWorkspace = ExecutionResources.PrimaryWorkspace;
    private const string InstanceResourcePrefix = "instance:";
    private readonly IReadOnlyList<IExecutionPeer> peers;

    public ExecutionTopology(string instance, IReadOnlySet<string> resources, IReadOnlyList<IExecutionPeer> peers)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instance);
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(peers);
        Instance = instance;
        this.peers = peers;
        var effectiveResources = new HashSet<string>(resources, StringComparer.Ordinal) { InstanceResource(instance) };
        Resources = effectiveResources;
        LocalInventory = new(instance, effectiveResources, [], new Dictionary<string, string>(StringComparer.Ordinal));
    }

    public static ExecutionTopology Standalone { get; } =
        new("local", new HashSet<string>(StringComparer.Ordinal) { PrimaryWorkspace }, []);

    public static string InstanceResource(string instance)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instance);
        return $"{InstanceResourcePrefix}{instance}";
    }

    public string Instance { get; }
    public IReadOnlySet<string> Resources { get; }
    public IReadOnlyList<IExecutionPeer> Peers => peers;
    public ExecutionSnapshot LocalInventory { get; }

    public async Task<ExecutionSnapshot> InspectAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (peers.Count == 0)
            return LocalInventory;
        var reports = await Task.WhenAll(
            peers.Select(async peer =>
            {
                try
                {
                    var inventory = await peer.InspectAsync(token);
                    return (Peer: peer, Inventory: (WorkerInventory?)inventory, Failure: (string?)null);
                }
                catch (InstanceUnavailableException error)
                {
                    token.ThrowIfCancellationRequested();
                    return (Peer: peer, Inventory: (WorkerInventory?)null, Failure: (string?)error.Message);
                }
            })
        );
        var available = reports
            .Where(report => report.Inventory is not null)
            .Select(report => (report.Peer, Inventory: report.Inventory!))
            .OrderBy(report => report.Inventory.Instance, StringComparer.Ordinal)
            .ToArray();
        var names = new HashSet<string>(StringComparer.Ordinal) { Instance };
        var duplicate = available.Select(report => report.Inventory.Instance).FirstOrDefault(id => !names.Add(id));
        if (duplicate is not null)
            throw new InvalidOperationException($"Duplicate execution instance '{duplicate}'.");
        return new(
            Instance,
            Resources,
            available,
            reports
                .Where(report => report.Failure is not null)
                .ToDictionary(report => report.Peer.Endpoint, report => report.Failure!, StringComparer.Ordinal)
        );
    }
}
