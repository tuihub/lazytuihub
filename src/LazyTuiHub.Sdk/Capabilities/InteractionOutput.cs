namespace LazyTuiHub.Sdk;

public sealed record InteractionOutput(Action<object> Write, Action<string> Notify);
