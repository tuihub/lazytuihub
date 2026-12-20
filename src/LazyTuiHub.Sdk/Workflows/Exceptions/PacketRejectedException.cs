namespace LazyTuiHub.Sdk;

public sealed class PacketRejectedException(string message, Exception cause) : Exception(message, cause);
