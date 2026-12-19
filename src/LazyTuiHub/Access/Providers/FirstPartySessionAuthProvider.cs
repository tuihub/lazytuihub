using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Access.Providers;

internal sealed class FirstPartySessionAuthProvider(IdentityStore store) : IAuthProvider
{
    public const string ProviderId = "session";
    private const int ProviderOrder = 10;

    public string Id => ProviderId;
    public int Order => ProviderOrder;

    public ClientAuthDescriptor GetClientDescriptor() =>
        new(ClientAuthDescriptor.FormMode, ProviderId, "LazyTuiHub Account");

    public AuthAttemptResult Authenticate(AccessRequestEnvironment environment)
    {
        if (
            string.IsNullOrEmpty(environment.BearerToken)
            || environment.BearerToken.StartsWith(ApiKeyAuthProvider.Prefix, StringComparison.Ordinal)
        )
            return AuthAttemptResult.Abstain;

        var session = store.FindActiveSession(environment.BearerToken, environment.TimestampUtc.ToUnixTimeSeconds());
        if (session is null)
            return AuthAttemptResult.Deny("SESSION_EXPIRED", "The session is no longer valid.");

        var (principal, expires) = session.Value;
        return AuthAttemptResult.Authenticated(
            new AuthenticatedSubject(
                principal.Id,
                principal.Name,
                principal.DisplayName,
                principal.Kind,
                AccessMode.All,
                DefaultSpace: principal.DefaultSpace,
                ExpiresAt: expires
            )
        );
    }
}
