# SessionGrant

**Type:** `object`

An explicit resource permission of the authenticated user.

- **`canRead`**: `boolean`, readOnly

  Output only. Whether the grant allows reading the resource.
- **`canWrite`**: `boolean`, readOnly

  Output only. Whether the grant allows writing the resource.
- **`uri`**: `string`, readOnly

  Output only. The granted LazyTuiHub resource URI.

**Example:**

```json
{
  "uri": "",
  "canRead": true,
  "canWrite": true
}
```
