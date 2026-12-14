using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Nodes;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Gallery;

public sealed class GalleryProviderOperations(string provider, IWorkflowExecutor workflows)
{
    [Capability("Search this gallery catalog provider by tag, title, or md5:<hash>.")]
    public Task<GalleryCatalogMetadata[]> SearchAsync(string query, CancellationToken token) =>
        RunSingleAsync<GalleryCatalogMetadata[]>("search", new(query), token);

    [Capability("Look up one gallery catalog entry by provider ID.")]
    public Task<GalleryCatalogMetadata> LookupAsync(string id, CancellationToken token) =>
        RunSingleAsync<GalleryCatalogMetadata>("lookup", new(id), token);

    [Capability("Import a gallery catalog entry or link it to an existing gallery item.")]
    public Task<GalleryImportedEntry> ImportAsync(string id, CancellationToken token, string? item = null) =>
        RunSingleAsync<GalleryImportedEntry>(
            "import",
            new(id, string.IsNullOrWhiteSpace(item) ? null : item.Trim()),
            token
        );

    private async Task<T> RunSingleAsync<T>(string action, GalleryImportRequest request, CancellationToken token)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(request.Query))
            throw new ArgumentException("A gallery query or external ID is required.", nameof(request));
        var trimmed = request.Query.Trim();
        var workflowName = $"{provider}.gallery.{action}";
        var collected = new List<T>();
        var boundaryInputs = new Dictionary<PipelinePort, IReadOnlyList<DataPacket>>
        {
            [new("provider", StreamNodes.Input)] = [new DataPacket<string>(trimmed)],
        };
        await workflows.RunAsync(
            workflowName,
            new PipelineContext(Input: request, Output: Collect, BoundaryInputs: boundaryInputs),
            token
        );
        return collected.Count == 1
            ? collected[0]
            : throw new InvalidOperationException(
                $"Workflow '{workflowName}' returned {collected.Count} {typeof(T).Name} results instead of 1."
            );

        ValueTask Collect(DataPacket packet, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (packet.Payload is T item)
            {
                lock (collected)
                    collected.Add(item);
            }
            return ValueTask.CompletedTask;
        }
    }
}
