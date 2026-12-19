using LazyTuiHub.Framework;

namespace LazyTuiHub.Sdk;

public interface IPermissionProvider
{
    string Id { get; }
    bool SupportsDirectGrants => false;

    IReadOnlyList<AccessibleSpace> ListAccessibleSpaces(
        AuthenticatedSubject subject,
        AccessRequestEnvironment environment
    );

    IReadOnlyList<UriGrant> ResolveGrants(
        AuthenticatedSubject subject,
        string targetSpace,
        AccessRequestEnvironment environment
    );
}
