namespace LazyTuiHub.Interaction;

public sealed record IssuedSession(string Token, string Space, DateTimeOffset Expires);
