using LazyTuiHub.Framework;

namespace LazyTuiHub.Access;

internal sealed record StoredPolicyRule(
    string SubjectKind,
    string SubjectId,
    string Uri,
    AccessMode Allow,
    AccessMode Deny
);
