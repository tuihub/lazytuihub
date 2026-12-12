# POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}:importIcs

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars/{calendar}:importIcs`
- **Operation ID:** `CalendarService_ImportCalendarIcs`
- **Tags:** CalendarService

Imports RFC 5545 `.ics` content into a local calendar, preserving standard
`VEVENT` fields and `X-LAZYTUIHUB-*` semantic extensions.

## Effective servers

- `/`

## Path parameters

- **`calendar` (required)**: `string`

  The calendar id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ImportCalendarIcsRequest](../models/ImportCalendarIcsRequest.md)

Request for ImportCalendarIcs.

- **`icsContent` (required)**: `string`

  Required. UTF-8 RFC 5545 `.ics` payload up to 8 MiB.
- **`name` (required)**: `string`

  Required. The target local calendar name, `calendars/{calendar}`.
- **`replaceExisting`**: `boolean`

  Optional. When true, removes existing events in this local calendar absent from the payload.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ImportCalendarIcsResponse](../models/ImportCalendarIcsResponse.md)

Response for ImportCalendarIcs.

- **`calendar`**: [Calendar](../models/Calendar.md)

  Updated target calendar metadata.
- **`importedEventCount`**: `integer`, format: `int32`

  Number of newly inserted events.
- **`removedEventCount`**: `integer`, format: `int32`

  Number of events removed when `replace_existing` is true.
- **`updatedEventCount`**: `integer`, format: `int32`

  Number of existing events updated by matching `(ical_uid, recurrence_id)`.
