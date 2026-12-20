namespace LazyTuiHub.Sdk;

public interface INodeContext
{
    PipelineNode Node { get; }
    PipelineContext Run { get; }

    IAsyncEnumerable<NodeInput> ReadEventsAsync();

    ValueTask WriteAsync<T>(
        string port,
        T value,
        CancellationToken cancellationToken,
        DataReference? reference = null,
        string? messageKey = null
    )
        where T : notnull;

    ValueTask WritePacketAsync(
        string port,
        DataPacket packet,
        CancellationToken cancellationToken,
        string? messageKey = null
    );
}
