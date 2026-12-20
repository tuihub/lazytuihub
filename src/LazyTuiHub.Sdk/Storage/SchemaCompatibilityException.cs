namespace LazyTuiHub.Sdk;

public sealed class SchemaCompatibilityException : InvalidOperationException
{
    public SchemaCompatibilityException() { }

    public SchemaCompatibilityException(string message)
        : base(message) { }

    public SchemaCompatibilityException(string message, Exception innerException)
        : base(message, innerException) { }
}
