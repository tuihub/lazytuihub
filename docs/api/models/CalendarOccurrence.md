# CalendarOccurrence

**Type:** `object`

A concrete occurrence of a calendar event expanded into a requested time window.

- **`allDay`**: `boolean`

  Whether this occurrence represents a floating all-day span.
- **`attributes`**: `object`

  Flat metadata attributes attached to the event.

  **Additional properties:**

  `string`
- **`badge`**: `string`

  Short icon or badge token.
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
- **`importance`**: `string`, format: `enum`, possible values: `"EVENT_IMPORTANCE_UNSPECIFIED", "LOW", "NORMAL", "HIGH", "LANDMARK"`

  Event importance tier.
- **`location`**: `string`

  Event location.
- **`ownerPluginId`**: `string`

  Producing plugin identifier, when populated by a plugin.
- **`priority`**: `integer`, format: `int32`

  RFC 5545 priority (`0..9`).
- **`readOnly`**: `boolean`

  Whether the underlying event is read-only to direct user editing.
- **`recurring`**: `boolean`

  Whether this occurrence was expanded from a recurring rule (`RRULE`).
- **`semanticKind`**: `string`, format: `enum`, possible values: `"EVENT_SEMANTIC_KIND_UNSPECIFIED", "SCHEDULE", "RECORD", "MILESTONE"`

  Event semantic classification.
- **`startDate`**: `string`, format: `date`

  Floating civil start date for all-day events, or viewer-local start date.
- **`startTime`**: `string`, format: `date-time`

  Occurrence start instant resolved in the requested viewer time zone.
- **`summary`**: `string`

  Event summary.
- **`targetReference`**: [EventTargetReference](../models/EventTargetReference.md)

  Optional link back to a domain object owned by another plugin.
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
  "semanticKind": "EVENT_SEMANTIC_KIND_UNSPECIFIED",
  "importance": "EVENT_IMPORTANCE_UNSPECIFIED",
  "badge": "",
  "ownerPluginId": "",
  "targetReference": {},
  "attributes": {
    "additionalProperty": ""
  },
  "readOnly": true,
  "recurring": true
}
```
