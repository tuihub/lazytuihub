using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using LazyTuiHub.Nodes;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

public sealed class AudioProviderOperations(string providerKey, IWorkflowExecutor executor)
{
    [Capability("Search this audio metadata provider by title, artist, MBID, or catalog code.")]
    public Task<AudioCatalogMetadata[]> SearchAsync(string query, CancellationToken token) =>
        InvokePipelineAsync<AudioCatalogMetadata[]>("search", new AudioImportRequest(query), token);

    [Capability("Fetch full audio catalog metadata for one external provider ID.")]
    public Task<AudioCatalogMetadata> LookupAsync(string externalId, CancellationToken token) =>
        InvokePipelineAsync<AudioCatalogMetadata>("lookup", new AudioImportRequest(externalId), token);

    [Capability("Import an audio catalog entry or attach it to an existing audio work.")]
    public Task<AudioImportedEntry> ImportAsync(string externalId, CancellationToken token, string? work = null) =>
        InvokePipelineAsync<AudioImportedEntry>(
            "import",
            new AudioImportRequest(externalId, string.IsNullOrWhiteSpace(work) ? null : work.Trim()),
            token
        );

    private async Task<TResult> InvokePipelineAsync<TResult>(
        string verb,
        AudioImportRequest payload,
        CancellationToken token
    )
        where TResult : class
    {
        if (string.IsNullOrWhiteSpace(payload.Text))
            throw new ArgumentException("Audio catalog query or ID cannot be blank.", nameof(payload));

        var pipelineId = $"{providerKey}.audio.{verb}";
        var outputs = new List<TResult>();
        var inputs = new Dictionary<PipelinePort, IReadOnlyList<DataPacket>>
        {
            [new("source", StreamNodes.Input)] = [new DataPacket<string>(payload.Text.Trim())],
        };
        await executor.RunAsync(
            pipelineId,
            new PipelineContext(
                Input: payload,
                Output: (packet, ct) =>
                {
                    ct.ThrowIfCancellationRequested();
                    if (packet.Payload is TResult matched)
                    {
                        lock (outputs)
                            outputs.Add(matched);
                    }
                    return ValueTask.CompletedTask;
                },
                BoundaryInputs: inputs
            ),
            token
        );

        if (outputs.Count != 1)
            throw new InvalidOperationException(
                $"Audio workflow '{pipelineId}' produced {outputs.Count} {typeof(TResult).Name} item(s); expected 1."
            );
        return outputs[0];
    }
}
