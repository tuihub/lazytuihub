namespace LazyTuiHub.Framework;

public sealed record IdempotencyReceipt(string ResourceId, string PayloadHash, DateTimeOffset CreatedAt);
