# IssuedGrantInfo

**Type:** `object`

An explicit resource URI grant issued to a target user.

- **`canRead`**: `boolean`, readOnly

  Output only. Whether the grant allows reading the resource.
- **`canWrite`**: `boolean`, readOnly

  Output only. Whether the grant allows writing the resource.
- **`uri`**: `string`, readOnly

  Output only. Canonical LazyTuiHub resource URI covered by the grant.
- **`username`**: `string`, readOnly

  Output only. Login username receiving the grant.

**Example:**

```json
{
  "username": "",
  "uri": "",
  "canRead": true,
  "canWrite": true
}
```
