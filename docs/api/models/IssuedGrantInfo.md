# IssuedGrantInfo

**Type:** `object`

An explicit resource URI rule issued to a target user or group.

- **`canManage`**: `boolean`, readOnly

  Output only. Whether the rule covers managing permissions on the resource.
- **`canRead`**: `boolean`, readOnly

  Output only. Whether the rule covers reading the resource.
- **`canWrite`**: `boolean`, readOnly

  Output only. Whether the rule covers writing the resource.
- **`denied`**: `boolean`, readOnly

  Output only. Whether this rule explicitly denies the covered modes instead
  of allowing them.
- **`subjectKind`**: `string`, readOnly

  Output only. Subject category: `principal` or `group`.
- **`uri`**: `string`, readOnly

  Output only. Canonical LazyTuiHub resource URI covered by the rule.
- **`username`**: `string`, readOnly

  Output only. Target username or group identifier receiving the rule.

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
