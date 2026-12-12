# POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calDavConnections/{calDavConnection}:sync

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calDavConnections/{calDavConnection}:sync`
- **Operation ID:** `CalendarService_SyncCalDavConnection`
- **Tags:** CalendarService

Re-discovers calendars and runs incremental sync for an active CalDAV connection.

## Effective servers

- `/`

## Path parameters

- **`calDavConnection` (required)**: `string`

  The calDavConnection id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [SyncCalDavConnectionRequest](../models/SyncCalDavConnectionRequest.md)

Request for SyncCalDavConnection.

- **`name` (required)**: `string`

  Required. CalDAV connection name, `calDavConnections/{cal_dav_connection}`.
- **`force`**: `boolean`

  Optional. When true, bypasses the `getctag` fast-path and forces full calendar reconciliation.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SyncCalDavConnectionResponse](../models/SyncCalDavConnectionResponse.md)

Response for SyncCalDavConnection.

- **`connection`**: [CalDavConnection](../models/CalDavConnection.md)

  Updated CalDAV connection status after synchronization.
- **`processedEventCount`**: `integer`, format: `int32`

  Number of events inserted, updated, or pruned during this pass.
- **`syncedCalendarCount`**: `integer`, format: `int32`

  Number of calendars synchronized during this pass.
