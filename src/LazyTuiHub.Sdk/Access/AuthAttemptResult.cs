namespace LazyTuiHub.Sdk;

public sealed record AuthAttemptResult(
    AuthAttemptStatus Status,
    AuthenticatedSubject? Subject = null,
    string? DenialReason = null,
    string? DenialMessage = null,
    bool Forbidden = false,
    string? SingleReadResourceUri = null
)
{
    public static AuthAttemptResult Abstain { get; } = new(AuthAttemptStatus.Abstain);

    public static AuthAttemptResult Deny(string reason, string message, bool forbidden = false) =>
        new(AuthAttemptStatus.Deny, null, reason, message, forbidden);

    public static AuthAttemptResult Authenticated(AuthenticatedSubject subject, string? singleReadResourceUri = null) =>
        new(AuthAttemptStatus.Authenticated, subject, null, null, false, singleReadResourceUri);
}
