# POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calDavConnections/{calDavConnection}:disconnect

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calDavConnections/{calDavConnection}:disconnect`
- **Operation ID:** `CalendarService_DisconnectCalDavConnection`
- **Tags:** CalendarService

Wipes stored CalDAV credentials and removes the connection. By default
preserves previously synced calendars as read-only unless `delete_calendars` is true.

## Effective servers

- `/`

## Path parameters

- **`calDavConnection` (required)**: `string`

  The calDavConnection id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [DisconnectCalDavConnectionRequest](../models/DisconnectCalDavConnectionRequest.md)

Request for DisconnectCalDavConnection.

- **`name` (required)**: `string`

  Required. CalDAV connection name, `calDavConnections/{cal_dav_connection}`.
- **`deleteCalendars`**: `boolean`

  Optional. When true, deletes synced calendars and events; when false, retains them read-only.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [DisconnectCalDavConnectionResponse](../models/DisconnectCalDavConnectionResponse.md)

Response for DisconnectCalDavConnection.

- **`deletedCalendarCount`**: `integer`, format: `int32`

  Number of calendars deleted when `delete_calendars` is true.
- **`preservedCalendarCount`**: `integer`, format: `int32`

  Number of calendars preserved as disconnected read-only snapshots when `delete_calendars` is false.
