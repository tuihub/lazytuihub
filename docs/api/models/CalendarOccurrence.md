# CalendarOccurrence

**Type:** `object`

A concrete occurrence of a calendar event expanded into a requested time window.

- **`allDay`**: `boolean`

  Whether this occurrence represents a floating all-day span.
- **`approximate`**: `boolean`

  Whether both times are approximate. The reported interval stays unchanged.
- **`calendar`**: `string`

  Resource name of the owning calendar, `calendars/{calendar}`.
- **`calendarColor`**: `string`

  Display accent color inherited from the owning calendar.
- **`calendarEvent`**: `string`

  Resource name of the underlying event, `calendars/{calendar}/events/{calendar_event}`.
- **`categories`**: `array of string`

  Event category tags.
- **`confirmation`**: `string`, format: `enum`, possible values: `"EVENT_CONFIRMATION_UNSPECIFIED", "CONFIRMED", "TENTATIVE", "CANCELLED"`

  RFC 5545 event confirmation (`STATUS`).
- **`description`**: `string`

  Event description.
- **`endDate`**: `string`, format: `date`

  Exclusive floating civil end date for all-day events, or viewer-local exclusive end date.
- **`endTime`**: `string`, format: `date-time`

  Occurrence end instant resolved in the requested viewer time zone.
- **`icalUid`**: `string`

  RFC 5545 event UID.
- **`location`**: `string`

  Event location.
- **`priority`**: `integer`, format: `int32`

  RFC 5545 priority (`0..9`).
- **`readOnly`**: `boolean`

  Whether the underlying event is read-only to direct user editing.
- **`recurring`**: `boolean`

  Whether this occurrence was expanded from a recurring rule (`RRULE`).
- **`startDate`**: `string`, format: `date`

  Floating civil start date for all-day events, or viewer-local start date.
- **`startTime`**: `string`, format: `date-time`

  Occurrence start instant resolved in the requested viewer time zone.
- **`summary`**: `string`

  Event summary.
- **`uri`**: `string`

  Event link URI.

**Example:**

```json
{
  "calendarEvent": "",
  "calendar": "",
  "icalUid": "",
  "summary": "",
  "description": "",
  "location": "",
  "uri": "",
  "calendarColor": "",
  "allDay": true,
  "startTime": "2000-01-01T00:00:00.000Z",
  "endTime": "2000-01-01T00:00:00.000Z",
  "startDate": "2000-01-01",
  "endDate": "2000-01-01",
  "confirmation": "EVENT_CONFIRMATION_UNSPECIFIED",
  "categories": [
    ""
  ],
  "priority": 1,
  "readOnly": true,
  "recurring": true,
  "approximate": true
}
```
