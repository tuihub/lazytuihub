namespace LazyTuiHub.Framework;

public sealed record DataReference(string Type, string Key, string Space = ResourceAccess.LocalSpace);
