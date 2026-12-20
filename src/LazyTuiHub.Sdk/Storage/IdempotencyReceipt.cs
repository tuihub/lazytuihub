namespace LazyTuiHub.Sdk;

public sealed record IdempotencyReceipt(string ResourceId, string PayloadHash, DateTimeOffset CreatedAt);
