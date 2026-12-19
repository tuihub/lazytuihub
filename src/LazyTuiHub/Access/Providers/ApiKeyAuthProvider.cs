using LazyTuiHub.Sdk;

namespace LazyTuiHub.Access.Providers;

internal sealed class ApiKeyAuthProvider(IdentityStore store) : IAuthProvider
{
    public const string ProviderId = "api-key";
    public const string Prefix = "lthk_";
    private const int ProviderOrder = 20;

    public string Id => ProviderId;
    public int Order => ProviderOrder;

    public ClientAuthDescriptor GetClientDescriptor() => new(ClientAuthDescriptor.FormMode, ProviderId, "API Key");

    public AuthAttemptResult Authenticate(AccessRequestEnvironment environment)
    {
        if (
            string.IsNullOrEmpty(environment.BearerToken)
            || !environment.BearerToken.StartsWith(Prefix, StringComparison.Ordinal)
        )
            return AuthAttemptResult.Abstain;

        var found = store.FindActiveApiKey(environment.BearerToken, environment.TimestampUtc.ToUnixTimeSeconds());
        if (found is null)
            return AuthAttemptResult.Deny("INVALID_API_KEY", "The API key is invalid or expired.");

        var (principal, key) = found.Value;
        return AuthAttemptResult.Authenticated(
            new AuthenticatedSubject(
                principal.Id,
                principal.Name,
                principal.DisplayName,
                principal.Kind,
                key.MaxMode,
                DefaultSpace: principal.DefaultSpace,
                PinnedSpace: key.ScopedSpace,
                ExpiresAt: key.ExpiresUnix is { } exp ? DateTimeOffset.FromUnixTimeSeconds(exp) : null
            )
        );
    }
}
