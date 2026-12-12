# GET /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calDavConnections

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calDavConnections`
- **Operation ID:** `CalendarService_ListCalDavConnections`
- **Tags:** CalendarService

Lists configured CalDAV account connections visible to the current account.

## Effective servers

- `/`

## Query parameters

- **`pageSize`**: `integer`, format: `int32`

  Optional. Maximum number of connections to return per page. Zero defaults to 50.
- **`pageToken`**: `string`

  Optional. Opaque continuation token from a prior ListCalDavConnections response.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ListCalDavConnectionsResponse](../models/ListCalDavConnectionsResponse.md)

Response for ListCalDavConnections.

- **`calDavConnections`**: array of [CalDavConnection](../models/CalDavConnection.md)

  Configured CalDAV connections visible to the caller in this page.
- **`nextPageToken`**: `string`

  Continuation token for the next page, or empty when complete.
