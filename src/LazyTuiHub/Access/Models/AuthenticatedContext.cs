using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Access;

internal sealed record AuthenticatedContext(
    AuthenticatedSubject Subject,
    AccessPrincipal Principal,
    string AuthProviderId,
    AccessRequestEnvironment Environment
);
