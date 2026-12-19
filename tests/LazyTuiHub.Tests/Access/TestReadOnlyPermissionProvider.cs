using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Tests;

internal sealed class TestReadOnlyPermissionProvider : IPermissionProvider
{
    public const string ProviderId = "test-readonly-policy";

    public string Id => ProviderId;
    public bool SupportsDirectGrants => false;

    public IReadOnlyList<UriGrant> ResolveGrants(
        AuthenticatedSubject subject,
        string targetSpace,
        AccessRequestEnvironment environment
    ) =>
        string.Equals(targetSpace, subject.DefaultSpace, StringComparison.Ordinal)
            ? [new(ResourceUri.SpaceRoot(targetSpace), AccessMode.Read)]
            : [];

    public IReadOnlyList<AccessibleSpace> ListAccessibleSpaces(
        AuthenticatedSubject subject,
        AccessRequestEnvironment environment
    )
    {
        var space = subject.DefaultSpace ?? ResourceAccess.LocalSpace;
        return [new(space, subject.DisplayName, IsDefault: true, CanManage: false, IsShared: false)];
    }
}
