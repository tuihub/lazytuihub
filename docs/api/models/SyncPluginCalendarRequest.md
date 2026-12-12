# SyncPluginCalendarRequest

**Type:** `object`

Request for SyncPluginCalendar.

- **`displayName` (required)**: `string`

  Required. Default upstream title shown when the user has not renamed the calendar.
- **`externalCalendarKey` (required)**: `string`

  Required. Stable calendar key unique within `owner_plugin_id`.
- **`ownerPluginId` (required)**: `string`

  Required. Producing plugin identifier (for example `lazytuihub.plugin.tuihub.games`).
- **`color`**: `string`

  Optional. Default display accent color applied when creating the calendar.
- **`description`**: `string`

  Optional. Default calendar description.
- **`events`**: array of [CalendarEvent](../models/CalendarEvent.md)

  Optional. Events to idempotently upsert by `(ical_uid, recurrence_id)`.
- **`localizedTitles`**: `object`

  Optional. Locale-keyed titles supplied by the producing plugin.

  **Additional properties:**

  `string`
- **`pruneMissingEvents`**: `boolean`

  Optional. When true, removes plugin events in this calendar not present in `events`.
- **`timeZone`**: `string`

  Optional. Default IANA time zone identifier.

**Example:**

```json
{
  "ownerPluginId": "",
  "externalCalendarKey": "",
  "displayName": "",
  "localizedTitles": {
    "additionalProperty": ""
  },
  "description": "",
  "color": "",
  "timeZone": "",
  "events": [
    {}
  ],
  "pruneMissingEvents": true
}
```
