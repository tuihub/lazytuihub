namespace LazyTuiHub.Sdk;

public sealed record AuthorizationDecision(AuthorizationDecisionAction Action, string? Note = null);
