# AudioOriginInfo

**Type:** `object`

Summary of one configured local audio folder origin or online connection.

- **`connected`**: `boolean`, readOnly

  Output only. Whether the connection currently has active credentials/provider.
- **`externalId`**: `string`, readOnly

  Output only. Provider-scoped external account or folder key.
- **`id`**: `string`, readOnly

  Output only. Unique connection identifier.
- **`label`**: `string`, readOnly

  Output only. Human-readable label.
- **`lastSyncTime`**: `string`, format: `date-time`, readOnly

  Output only. Last completed sync timestamp.
- **`local`**: `boolean`, readOnly

  Output only. True for local folder scans; false for online account connections.
- **`rootPath`**: `string`, readOnly

  Output only. Normalized root directory path for local folders.
- **`scanner`**: `string`, readOnly

  Output only. Scanner or online provider identifier.
- **`workCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of present audio works observed under this connection.

**Example:**

```json
{
  "id": "",
  "scanner": "",
  "rootPath": "",
  "label": "",
  "lastSyncTime": "2000-01-01T00:00:00.000Z",
  "workCount": 1,
  "local": true,
  "connected": true,
  "externalId": ""
}
```
