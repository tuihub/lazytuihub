# GET /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}:exportIcs

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}:exportIcs`
- **Operation ID:** `CalendarService_ExportCalendarIcs`
- **Tags:** CalendarService

Exports a calendar and its events as an RFC 5545 `.ics` document including
`PRIORITY` and `X-LAZYTUIHUB-*` extension properties.

## Effective servers

- `/`

## Path parameters

- **`calendar` (required)**: `string`

  The calendar id.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ExportCalendarIcsResponse](../models/ExportCalendarIcsResponse.md)

Response for ExportCalendarIcs.

- **`icsContent`**: `string`

  Serialized RFC 5545 `.ics` document.
- **`suggestedFilename`**: `string`

  Suggested `.ics` filename derived from the calendar title.
