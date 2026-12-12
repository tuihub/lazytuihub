# POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}:refresh

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}:refresh`
- **Operation ID:** `CalendarService_RefreshCalendar`
- **Tags:** CalendarService

Refreshes a remote `.ics` subscription calendar through the workflow pipeline.
Fetch or parse failures retain previously synced events and persist `last_sync_error`.

## Effective servers

- `/`

## Path parameters

- **`calendar` (required)**: `string`

  The calendar id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [RefreshCalendarRequest](../models/RefreshCalendarRequest.md)

Request for RefreshCalendar.

- **`name` (required)**: `string`

  Required. The subscription calendar name, `calendars/{calendar}`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [RefreshCalendarResponse](../models/RefreshCalendarResponse.md)

Response for RefreshCalendar.

- **`calendar`**: [Calendar](../models/Calendar.md)

  Updated calendar state after the refresh attempt.
- **`removedEventCount`**: `integer`, format: `int32`

  Number of stale upstream events pruned during snapshot reconciliation.
- **`upsertedEventCount`**: `integer`, format: `int32`

  Number of events inserted or updated from the fetched `.ics` snapshot.
