# ConfigureAccessGrantRequest

**Type:** `object`

Request for ConfigureAccessGrant.

- **`mode` (required)**: `string`

  Required. Permission mode to apply: `read`, `write`, `read-write`,
  `manage`, `all`, or `none` to revoke the rule.
- **`uri` (required)**: `string`

  Required. Canonical LazyTuiHub resource URI under a space, owned device,
  or system scope.
- **`username` (required)**: `string`

  Required. Target username or group identifier receiving or losing the rule.
- **`denied`**: `boolean`

  Optional. When true, stores an explicit deny rule instead of an allow rule.
- **`subjectKind`**: `string`

  Optional. Target subject kind: `principal` (default) or `group`.

**Example:**

```json
{
  "username": "",
  "uri": "",
  "mode": "",
  "subjectKind": "",
  "denied": true
}
```
