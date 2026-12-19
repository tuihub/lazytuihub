# ConfigureAccessGrantResponse

**Type:** `object`

Response for ConfigureAccessGrant.

- **`canManage`**: `boolean`, readOnly

  Output only. Whether the resulting rule covers managing permissions.
- **`canRead`**: `boolean`, readOnly

  Output only. Whether the resulting rule covers reading the resource.
- **`canWrite`**: `boolean`, readOnly

  Output only. Whether the resulting rule covers writing the resource.
- **`denied`**: `boolean`, readOnly

  Output only. Whether the resulting rule is an explicit deny rule.
- **`subjectKind`**: `string`, readOnly

  Output only. Subject category: `principal` or `group`.
- **`uri`**: `string`, readOnly

  Output only. Canonical LazyTuiHub resource URI that was updated.
- **`username`**: `string`, readOnly

  Output only. Target username or group identifier whose rule was updated.

**Example:**

```json
{
  "username": "",
  "uri": "",
  "canRead": true,
  "canWrite": true,
  "canManage": true,
  "denied": true,
  "subjectKind": ""
}
```
