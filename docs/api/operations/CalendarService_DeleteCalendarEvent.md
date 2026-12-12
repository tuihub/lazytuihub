# DELETE /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}/events/{event}

- **Method:** `DELETE`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}/events/{event}`
- **Operation ID:** `CalendarService_DeleteCalendarEvent`
- **Tags:** CalendarService

Deletes an event from a local calendar. Read-only subscription and plugin
calendars reject deletion with FAILED_PRECONDITION (`CALENDAR_READ_ONLY`).

## Effective servers

- `/`

## Path parameters

- **`calendar` (required)**: `string`

  The calendar id.
- **`event` (required)**: `string`

  The event id.

## Responses

### 200 OK
