using LazyTuiHub.Desktop.Connection;
using LazyTuiHub.Framework;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Desktop;

internal static class DesktopAccess
{
    internal static bool Allows(
        WorkspaceConnectionManager connections,
        string? resource,
        AccessMode mode = AccessMode.Read
    )
    {
        if (resource is null)
            return true;
        if (connections.Current?.Services.GetService<ResourceAccess>() is { } local)
            return local.Allows(resource, mode);
        if (connections.Identity is not { } identity)
            return false;
        return identity.Grants.Any(grant =>
                ResourceUri.Covers(grant.Uri, resource)
                && (!mode.HasFlag(AccessMode.Write) || grant.CanWrite)
                && (!mode.HasFlag(AccessMode.Read) || grant.CanRead)
            )
            || (
                identity.OwnsAccount
                && ResourceUri.Segments(resource) is [not "core", "accounts", var account, ..]
                && string.Equals(account, identity.Account, StringComparison.Ordinal)
            );
    }
}
