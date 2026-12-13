using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Nodes;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed class ProviderOperations(string provider, IWorkflowExecutor workflows)
{
    [Capability("Search this provider by title.")]
    public Task<GameMetadata[]> Search(string query, CancellationToken token) =>
        Execute<GameMetadata[]>("search", new(query), token);

    [Capability("Retrieve the provider's metadata for one source ID.")]
    public Task<GameMetadata> Lookup(string sourceId, CancellationToken token) =>
        Execute<GameMetadata>("lookup", new(sourceId), token);

    [Capability("Import a catalog entry into the library.")]
    public Task<GameEntry> Import(string sourceId, CancellationToken token, string? game = null) =>
        Execute<GameEntry>("import", new(sourceId, game), token);

    private async Task<T> Execute<T>(string action, GameRequest input, CancellationToken token)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(input.Text))
            throw new InvalidOperationException("The game query needs a title or source ID.");
        var workflow = provider + "." + action;
        var results = new List<T>();
        var boundaryInputs = new Dictionary<PipelinePort, IReadOnlyList<DataPacket>>
        {
            [new("provider", StreamNodes.Input)] = [new DataPacket<string>(input.Text)],
        };
        await workflows.RunAsync(
            workflow,
            new PipelineContext(Input: input, Output: Collect, BoundaryInputs: boundaryInputs),
            token
        );
        return results.Count == 1
            ? results[0]
            : throw new InvalidOperationException(
                $"Workflow '{workflow}' must return one {typeof(T).Name} result, received {results.Count}."
            );

        ValueTask Collect(DataPacket packet, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (packet.Payload is T item)
            {
                lock (results)
                    results.Add(item);
            }
            return ValueTask.CompletedTask;
        }
    }
}
