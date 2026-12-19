# WorkspaceSession

**Type:** `object`

Summary of the current caller's session and permissions.

- **`authProviderId`**: `string`, readOnly

  Output only. Identifier of the authentication provider that authenticated
  this request.
- **`canCreateSpaces`**: `boolean`, readOnly

  Output only. Whether the caller may create additional workspace spaces.
- **`canManageOperations`**: `boolean`, readOnly

  Output only. Whether the caller has write access to system operations.
- **`displayName`**: `string`, readOnly

  Output only. Human-readable display name of the authenticated subject.
- **`expireTime`**: `string`, format: `date-time`, readOnly

  Output only. Time when the bearer session expires, omitted in local mode.
- **`grants`**: array of [WorkspaceGrant](../models/WorkspaceGrant.md), readOnly

  Output only. Explicit resource URI rules for the active space.
- **`managesSpace`**: `boolean`, readOnly

  Output only. Whether the caller holds management permission on the active
  workspace space.
- **`maxMode`**: `string`, readOnly

  Output only. Effective permission mode ceiling enforced on this request.
- **`principalId`**: `string`, readOnly

  Output only. Stable principal identifier of the authenticated subject.
- **`space`**: `string`, readOnly

  Output only. The active space identifier for this request.
- **`username`**: `string`, readOnly

  Output only. The authenticated username, or `local` when access control is
  disabled.

**Example:**

```json
{
  "username": "",
  "space": "",
  "expireTime": "2000-01-01T00:00:00.000Z",
  "managesSpace": true,
  "canManageOperations": true,
  "grants": [
    {}
  ],
  "principalId": "",
  "displayName": "",
  "authProviderId": "",
  "maxMode": "",
  "canCreateSpaces": true
}
```
