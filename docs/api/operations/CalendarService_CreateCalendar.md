# POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/calendars`
- **Operation ID:** `CalendarService_CreateCalendar`
- **Tags:** CalendarService

Creates a user-owned local calendar. Supplying a repeated `request_id` with
matching inputs returns the original calendar idempotently.

Example HTTP request, with `BASE_URL` set to the plugin API base URL:

```sh
curl -X POST "${BASE_URL}/v1/calendars" \
  -H 'Content-Type: application/json' \
  -d '{"displayName":"Personal","color":"#2563eb","timeZone":"Asia/Shanghai","visible":true}'
```

## Effective servers

- `/`

## Query parameters

- **`calendarId`**: `string`

  Optional. Lowercase hyphenated UUID for the calendar. Generated when omitted.
- **`requestId`**: `string`

  Optional. UUID version 4 deduplicating retries of this creation request.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [Calendar](../models/Calendar.md)

A calendar container in the user's workspace, backed by local storage, a
remote RFC 5545 iCalendar subscription, or another LazyTuiHub plugin.

- **`caldavConnection`**: `string`, readOnly

  Output only. Associated CalDAV connection name when `source_kind` is `CALDAV`.
- **`canEditEvents`**: `boolean`, readOnly

  Output only. Whether the caller may create, edit, or delete events in this calendar.
- **`canManage`**: `boolean`, readOnly

  Output only. Whether the caller may update settings, refresh, or delete this calendar.
- **`color`**: `string`

  Optional. Display accent color (for example `#2563eb`).
- **`description`**: `string`

  Optional. Human-readable description of the calendar.
- **`displayName`**: `string`

  Optional. User-visible title. For subscriptions and plugin calendars, a
  non-empty user title overrides the upstream title across refreshes and syncs.
- **`eventCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of stored events currently belonging to this calendar.
- **`externalCalendarKey`**: `string`, readOnly

  Output only. Stable plugin-scoped key when `source_kind` is `PLUGIN`.
- **`lastSyncError`**: `string`, readOnly

  Output only. Diagnostic message from the last failed refresh, or empty when healthy.
- **`lastSyncTime`**: `string`, format: `date-time`, readOnly

  Output only. Time of the most recent successful refresh or plugin sync.
- **`localizedTitles`**: `object`

  Optional. Locale-keyed titles (for example `zh-CN`) supplied by plugin
  integrations when no user override is set.

  **Additional properties:**

  `string`
- **`name`**: `string`

  Identifier. The calendar resource name, in the form `calendars/{calendar}`.
- **`ownerPluginId`**: `string`, readOnly

  Output only. Owning plugin identifier when `source_kind` is `PLUGIN`.
- **`remoteUri`**: `string`, readOnly

  Output only. Remote CalDAV calendar collection URI when `source_kind` is `CALDAV`.
- **`sourceKind`**: `string`, format: `enum`, possible values: `"CALENDAR_SOURCE_KIND_UNSPECIFIED", "LOCAL", "SUBSCRIPTION", "PLUGIN", "CALDAV"`, readOnly

  Output only. How this calendar is managed and populated.
- **`subscriptionUri`**: `string`, readOnly

  Output only. Normalized HTTP or HTTPS `.ics` URI for subscription calendars.
- **`timeZone`**: `string`

  Optional. Default IANA time zone identifier for this calendar.
- **`visible`**: `boolean`

  Optional. Whether occurrences from this calendar appear by default in views.

## Responses

### 200 OK

**Content type:** `application/json`

*Schema `Calendar` is shown above.*
