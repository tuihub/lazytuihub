namespace LazyTuiHub.Sdk;

public sealed record SecretInput(Func<string> Read);
