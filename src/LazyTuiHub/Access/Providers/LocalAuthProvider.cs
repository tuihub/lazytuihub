using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Access.Providers;

internal sealed class LocalAuthProvider : IAuthProvider
{
    public const string ProviderId = "local";

    public string Id => ProviderId;
    public int Order => 0;

    public ClientAuthDescriptor GetClientDescriptor() =>
        new(ClientAuthDescriptor.NoneMode, ProviderId, "Local Workspace");

    public AuthAttemptResult Authenticate(AccessRequestEnvironment environment) =>
        AuthAttemptResult.Authenticated(
            new AuthenticatedSubject(
                ResourceAccess.LocalSpace,
                ResourceAccess.LocalSpace,
                "Local",
                PrincipalKind.User,
                AccessMode.All,
                DefaultSpace: ResourceAccess.LocalSpace
            )
        );
}
