namespace LazyTuiHub.Sdk;

public sealed class AccessRequiredException() : InvalidOperationException("A valid user session is required.");
