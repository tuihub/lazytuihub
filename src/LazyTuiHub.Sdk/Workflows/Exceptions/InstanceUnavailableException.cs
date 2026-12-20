namespace LazyTuiHub.Sdk;

public sealed class InstanceUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
