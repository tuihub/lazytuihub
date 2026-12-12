# POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calDavConnections:connectCalDavAccount

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calDavConnections:connectCalDavAccount`
- **Operation ID:** `CalendarService_ConnectCalDavAccount`
- **Tags:** CalendarService

Connects a CalDAV account via RFC 6764 / RFC 4791 discovery, encrypts the
credential at rest, discovers VEVENT calendars, and runs an initial sync.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ConnectCalDavAccountRequest](../models/ConnectCalDavAccountRequest.md)

Request for ConnectCalDavAccount.

- **`secret` (required)**: `string`

  Required. Password, app-specific password, or Bearer token. Encrypted at rest and never returned.
- **`serverUri` (required)**: `string`

  Required. CalDAV server base URL, principal URL, or direct calendar collection URL.
- **`authMode`**: `string`, format: `enum`, possible values: `"CAL_DAV_AUTH_MODE_UNSPECIFIED", "CAL_DAV_AUTH_MODE_BASIC", "CAL_DAV_AUTH_MODE_BEARER"`

  Optional. Authentication mode (`BASIC` or `BEARER`). Defaults to `BASIC`.
- **`displayName`**: `string`

  Optional. User-visible label for this CalDAV connection.
- **`username`**: `string`

  Optional. Username for HTTP Basic authentication.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ConnectCalDavAccountResponse](../models/ConnectCalDavAccountResponse.md)

Response for ConnectCalDavAccount.

- **`calendars`**: array of [Calendar](../models/Calendar.md)

  Discovered and initially synced CalDAV calendars belonging to this connection.
- **`connection`**: [CalDavConnection](../models/CalDavConnection.md)

  The newly connected CalDAV account record (without credentials).
