# GET /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calDavConnections/{calDavConnection}

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calDavConnections/{calDavConnection}`
- **Operation ID:** `CalendarService_GetCalDavConnection`
- **Tags:** CalendarService

Reads a single CalDAV account connection by resource name.

## Effective servers

- `/`

## Path parameters

- **`calDavConnection` (required)**: `string`

  The calDavConnection id.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [CalDavConnection](../models/CalDavConnection.md)

A configured RFC 4791 CalDAV account connection. Credentials are encrypted
at rest and never returned in API responses.

- **`authMode`**: `string`, format: `enum`, possible values: `"CAL_DAV_AUTH_MODE_UNSPECIFIED", "CAL_DAV_AUTH_MODE_BASIC", "CAL_DAV_AUTH_MODE_BEARER"`, readOnly

  Output only. Authentication scheme configured for this connection.
- **`calendarCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of discovered CalDAV calendars currently attached to this connection.
- **`calendarHomeUri`**: `string`, readOnly

  Output only. Discovered RFC 4791 `calendar-home-set` or direct calendar collection URI.
- **`canManage`**: `boolean`, readOnly

  Output only. Whether the caller may sync or disconnect this connection.
- **`displayName`**: `string`

  Optional. User-visible label for this CalDAV account connection.
- **`lastSyncError`**: `string`, readOnly

  Output only. Diagnostic message from the last failed sync, or empty when healthy.
- **`lastSyncTime`**: `string`, format: `date-time`, readOnly

  Output only. Time of the most recent successful sync across this connection.
- **`name`**: `string`

  Identifier. Connection resource name, `calDavConnections/{cal_dav_connection}`.
- **`serverUri`**: `string`, readOnly

  Output only. Normalized CalDAV server entry URI.
- **`username`**: `string`, readOnly

  Output only. Username associated with HTTP Basic authentication, if any.
