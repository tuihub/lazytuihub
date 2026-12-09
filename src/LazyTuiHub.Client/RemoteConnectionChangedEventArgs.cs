namespace LazyTuiHub.Client;

public sealed class RemoteConnectionChangedEventArgs(RemoteConnectionStatus status) : EventArgs
{
    public RemoteConnectionStatus Status { get; } = status;
}
