# GET /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars:checkCalendarAccess

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars:checkCalendarAccess`
- **Operation ID:** `CalendarService_CheckCalendarAccess`
- **Tags:** CalendarService

Checks which workspace-level calendar permissions the current account holds.

## Effective servers

- `/`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [CheckCalendarAccessResponse](../models/CheckCalendarAccessResponse.md)

Response for CheckCalendarAccess.

- **`canWrite`**: `boolean`

  Whether the caller can create, subscribe, or modify calendars in this workspace.
