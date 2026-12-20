using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugins;

public sealed record ResourceDebugGrantMatch(string Uri, AccessMode Allow, AccessMode Deny);
