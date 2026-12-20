using LazyTuiHub.Sdk;

namespace LazyTuiHub.Access;

internal static class GrantControlPolicy
{
    public static bool TryResolveControl(
        string uri,
        out string controlUri,
        out AccessMode controlMode,
        out string? scopedSpace
    )
    {
        scopedSpace = null;
        controlMode = AccessMode.Manage;
        string[] segments;
        try
        {
            segments = ResourceUri.Segments(uri);
        }
        catch (ArgumentException)
        {
            controlUri = string.Empty;
            return false;
        }
        switch (segments)
        {
            case [var space, ..] when ResourceUri.IsSpaceId(space):
                controlUri = ResourceUri.SpaceRoot(space);
                scopedSpace = space;
                return true;
            case [ResourceUri.CoreAuthority, "devices", var device, ..]:
                controlUri = ResourceUri.DeviceRoot(device);
                return true;
            case [ResourceUri.CoreAuthority, "system", ..]:
            case [ResourceUri.CoreAuthority, "plugins", ..]:
                controlUri = AccountAuthority.UsersUri;
                controlMode = AccessMode.Write;
                return true;
            default:
                controlUri = string.Empty;
                return false;
        }
    }

    public static string NormalizeSubjectKind(string? subjectKind) =>
        (subjectKind ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "" or "PRINCIPAL" or "USER" => IdentityStore.PrincipalSubjectKind,
            "GROUP" => IdentityStore.GroupSubjectKind,
            _ => throw new ArgumentException("Subject kind must be 'principal' or 'group'.", nameof(subjectKind)),
        };
}
