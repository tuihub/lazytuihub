# DisconnectCalDavConnectionRequest

**Type:** `object`

Request for DisconnectCalDavConnection.

- **`name` (required)**: `string`

  Required. CalDAV connection name, `calDavConnections/{cal_dav_connection}`.
- **`deleteCalendars`**: `boolean`

  Optional. When true, deletes synced calendars and events; when false, retains them read-only.

**Example:**

```json
{
  "name": "",
  "deleteCalendars": true
}
```
