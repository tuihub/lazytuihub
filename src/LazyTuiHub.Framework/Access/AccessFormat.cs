using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public static class AccessFormat
{
    public static string FormatMode(AccessMode mode) =>
        mode switch
        {
            AccessMode.All => "all",
            AccessMode.ReadWrite => "read-write",
            AccessMode.Read => "read",
            AccessMode.Write => "write",
            AccessMode.Manage => "manage",
            AccessMode.None => "none",
            _ => FormatCompositeMode(mode),
        };

    public static AccessMode ParseMode(string raw) =>
        raw.Trim().ToUpperInvariant() switch
        {
            "READ" => AccessMode.Read,
            "WRITE" => AccessMode.Write,
            "READ-WRITE" or "READWRITE" => AccessMode.ReadWrite,
            "MANAGE" => AccessMode.Manage,
            "ALL" => AccessMode.All,
            "NONE" => AccessMode.None,
            _ => throw new ArgumentException("Choose read, write, read-write, manage, all, or none.", nameof(raw)),
        };

    public static string FormatFlowStatus(AuthorizationFlowStatus status) =>
        status switch
        {
            AuthorizationFlowStatus.Pending => "pending",
            AuthorizationFlowStatus.Approved => "approved",
            AuthorizationFlowStatus.Denied => "denied",
            AuthorizationFlowStatus.Cancelled => "cancelled",
            AuthorizationFlowStatus.Expired => "expired",
            _ => "pending",
        };

    public static AuthorizationFlowStatus ParseFlowStatus(string raw) =>
        raw.Trim().ToUpperInvariant() switch
        {
            "PENDING" => AuthorizationFlowStatus.Pending,
            "APPROVED" => AuthorizationFlowStatus.Approved,
            "DENIED" => AuthorizationFlowStatus.Denied,
            "CANCELLED" or "CANCELED" => AuthorizationFlowStatus.Cancelled,
            "EXPIRED" => AuthorizationFlowStatus.Expired,
            _ => throw new ArgumentException("Choose pending, approved, denied, cancelled, or expired.", nameof(raw)),
        };

    public static AuthorizationDecisionAction ParseDecisionAction(string raw) =>
        raw.Trim().ToUpperInvariant() switch
        {
            "APPROVE" or "APPROVED" => AuthorizationDecisionAction.Approve,
            "DENY" or "DENIED" or "REJECT" => AuthorizationDecisionAction.Deny,
            "CANCEL" or "CANCELLED" or "CANCELED" => AuthorizationDecisionAction.Cancel,
            _ => throw new ArgumentException("Choose approve, deny, or cancel.", nameof(raw)),
        };

    private static string FormatCompositeMode(AccessMode mode)
    {
        var parts = new List<string>(capacity: 3);
        if (mode.HasFlag(AccessMode.Read))
            parts.Add("read");
        if (mode.HasFlag(AccessMode.Write))
            parts.Add("write");
        if (mode.HasFlag(AccessMode.Manage))
            parts.Add("manage");
        return string.Join('-', parts);
    }
}
