# ConfigureAccessGrantResponse

**Type:** `object`

Response for ConfigureAccessGrant.

- **`canRead`**: `boolean`, readOnly

  Output only. Whether the resulting grant allows reading the resource.
- **`canWrite`**: `boolean`, readOnly

  Output only. Whether the resulting grant allows writing the resource.
- **`uri`**: `string`, readOnly

  Output only. Canonical LazyTuiHub resource URI that was updated.
- **`username`**: `string`, readOnly

  Output only. Login username whose grant was updated.

**Example:**

```json
{
  "username": "",
  "uri": "",
  "canRead": true,
  "canWrite": true
}
```
