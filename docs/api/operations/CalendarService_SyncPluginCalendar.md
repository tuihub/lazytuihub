# POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/pluginCalendars:syncPluginCalendar

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/pluginCalendars:syncPluginCalendar`
- **Operation ID:** `CalendarService_SyncPluginCalendar`
- **Tags:** CalendarService

Ensures a plugin-owned calendar exists and idempotently upserts events by
`(ical_uid, recurrence_id)` without overwriting user display overrides.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [SyncPluginCalendarRequest](../models/SyncPluginCalendarRequest.md)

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

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SyncPluginCalendarResponse](../models/SyncPluginCalendarResponse.md)

Response for SyncPluginCalendar.

- **`calendar`**: [Calendar](../models/Calendar.md)

  The ensured or updated plugin calendar.
- **`removedEventCount`**: `integer`, format: `int32`

  Number of events pruned when `prune_missing_events` is true.
- **`upsertedEventCount`**: `integer`, format: `int32`

  Number of events inserted or updated.
