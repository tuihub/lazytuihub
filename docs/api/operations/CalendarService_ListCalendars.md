# GET /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars`
- **Operation ID:** `CalendarService_ListCalendars`
- **Tags:** CalendarService

Lists calendars readable by the current account in stable resource-ID order.

## Effective servers

- `/`

## Query parameters

- **`pageSize`**: `integer`, format: `int32`

  Optional. Maximum number of calendars to return per page. Zero defaults to 50.
- **`pageToken`**: `string`

  Optional. Opaque continuation token from a prior ListCalendars response.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ListCalendarsResponse](../models/ListCalendarsResponse.md)

Response for ListCalendars.

- **`calendars`**: array of [Calendar](../models/Calendar.md)

  The calendars visible to the caller in this page.
- **`nextPageToken`**: `string`

  Continuation token for the next page, or empty when complete.
