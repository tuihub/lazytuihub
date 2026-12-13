# ConfigureAccessGrantRequest

**Type:** `object`

Request for ConfigureAccessGrant.

- **`mode` (required)**: `string`

  Required. Permission mode to apply: `read`, `write`, `read-write`, or
  `none` to revoke the grant.
- **`uri` (required)**: `string`

  Required. Canonical LazyTuiHub resource URI under an account or owned
  device jobs scope.
- **`username` (required)**: `string`

  Required. Login username receiving or losing the grant.

**Example:**

```json
{
  "username": "",
  "uri": "",
  "mode": ""
}
```
