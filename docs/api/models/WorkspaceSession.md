# WorkspaceSession

**Type:** `object`

Summary of the current caller's session and permissions.

- **`account`**: `string`, readOnly

  Output only. The active account identifier for this request.
- **`canManageOperations`**: `boolean`, readOnly

  Output only. Whether the caller has write access to system operations.
- **`expireTime`**: `string`, format: `date-time`, readOnly

  Output only. Time when the bearer session expires, omitted in local mode.
- **`grants`**: array of [WorkspaceGrant](../models/WorkspaceGrant.md), readOnly

  Output only. Explicit resource URI grants for the active account.
- **`ownsAccount`**: `boolean`, readOnly

  Output only. Whether the caller owns the active account.
- **`username`**: `string`, readOnly

  Output only. The authenticated username, or `local` when access control is
  disabled.

**Example:**

```json
{
  "username": "",
  "account": "",
  "expireTime": "2000-01-01T00:00:00.000Z",
  "ownsAccount": true,
  "canManageOperations": true,
  "grants": [
    {}
  ]
}
```
