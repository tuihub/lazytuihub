# GET /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}/events

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}/events`
- **Operation ID:** `CalendarService_ListCalendarEvents`
- **Tags:** CalendarService

Lists stored event definitions belonging to one calendar.

## Effective servers

- `/`

## Path parameters

- **`calendar` (required)**: `string`

  The calendar id.

## Query parameters

- **`pageSize`**: `integer`, format: `int32`

  Optional. Maximum number of events to return per page. Zero defaults to 50.
- **`pageToken`**: `string`

  Optional. Opaque continuation token from a prior ListCalendarEvents response.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ListCalendarEventsResponse](../models/ListCalendarEventsResponse.md)

Response for ListCalendarEvents.

- **`calendarEvents`**: array of [CalendarEvent](../models/CalendarEvent.md)

  Stored event definitions belonging to the requested calendar.
- **`nextPageToken`**: `string`

  Continuation token for the next page, or empty when complete.
