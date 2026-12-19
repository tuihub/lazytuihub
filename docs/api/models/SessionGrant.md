# SessionGrant

**Type:** `object`

An explicit resource permission of the authenticated user.

- **`canManage`**: `boolean`, readOnly

  Output only. Whether the grant covers managing permissions on the resource.
- **`canRead`**: `boolean`, readOnly

  Output only. Whether the grant covers reading the resource.
- **`canWrite`**: `boolean`, readOnly

  Output only. Whether the grant covers writing the resource.
- **`denied`**: `boolean`, readOnly

  Output only. Whether this rule explicitly denies the covered modes instead
  of allowing them.
- **`uri`**: `string`, readOnly

  Output only. The granted LazyTuiHub resource URI.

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
