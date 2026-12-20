namespace LazyTuiHub.Sdk;

public sealed record DataReference(string Type, string Key, string Space = IResourceAccess.LocalSpace);
