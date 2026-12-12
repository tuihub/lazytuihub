# DELETE /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}

- **Method:** `DELETE`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}`
- **Operation ID:** `CalendarService_DeleteCalendar`
- **Tags:** CalendarService

Deletes a calendar. Set `force` to true to also delete stored child events;
otherwise deletion fails with FAILED_PRECONDITION if the calendar is non-empty.

## Effective servers

- `/`

## Path parameters

- **`calendar` (required)**: `string`

  The calendar id.

## Query parameters

- **`force`**: `boolean`

  Optional. When true, deletes all child events belonging to this calendar.
  When false, fails with FAILED_PRECONDITION if the calendar still contains events.

## Responses

### 200 OK
