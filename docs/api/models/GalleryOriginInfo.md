# GalleryOriginInfo

**Type:** `object`

Summary of a configured local folder origin or online account connection.

- **`assetCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of currently present observations under this connection.
- **`connected`**: `boolean`, readOnly

  Output only. Whether the connection currently has active credentials/provider.
- **`externalId`**: `string`, readOnly

  Output only. Provider-scoped external account or folder key.
- **`id`**: `string`, readOnly

  Output only. Unique connection identifier.
- **`label`**: `string`, readOnly

  Output only. Human-readable folder or account label.
- **`lastSyncTime`**: `string`, format: `date-time`, readOnly

  Output only. Timestamp of the last completed scan or sync.
- **`local`**: `boolean`, readOnly

  Output only. True for local folder scans; false for online account connections.
- **`rootPath`**: `string`, readOnly

  Output only. Normalized root directory path for local folder connections.
- **`scanner`**: `string`, readOnly

  Output only. Scanner or online provider identifier.

**Example:**

```json
{
  "id": "",
  "scanner": "",
  "rootPath": "",
  "label": "",
  "lastSyncTime": "2000-01-01T00:00:00.000Z",
  "assetCount": 1,
  "local": true,
  "connected": true,
  "externalId": ""
}
```
