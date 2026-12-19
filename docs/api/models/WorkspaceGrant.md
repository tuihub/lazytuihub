# WorkspaceGrant

**Type:** `object`

An explicit resource permission rule compiled for the caller.

- **`canManage`**: `boolean`, readOnly

  Output only. Whether the rule covers managing permissions on the resource.
- **`canRead`**: `boolean`, readOnly

  Output only. Whether the rule covers reading the resource.
- **`canWrite`**: `boolean`, readOnly

  Output only. Whether the rule covers writing the resource.
- **`denied`**: `boolean`, readOnly

  Output only. Whether this rule explicitly denies the covered modes instead
  of allowing them.
- **`uri`**: `string`, readOnly

  Output only. The targeted LazyTuiHub resource URI.

**Example:**

```json
{
  "uri": "",
  "canRead": true,
  "canWrite": true,
  "canManage": true,
  "denied": true
}
```
