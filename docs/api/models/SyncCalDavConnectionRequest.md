# SyncCalDavConnectionRequest

**Type:** `object`

Request for SyncCalDavConnection.

- **`name` (required)**: `string`

  Required. CalDAV connection name, `calDavConnections/{cal_dav_connection}`.
- **`force`**: `boolean`

  Optional. When true, bypasses the `getctag` fast-path and forces full calendar reconciliation.

**Example:**

```json
{
  "name": "",
  "force": true
}
```
