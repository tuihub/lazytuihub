# POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/occurrences:query

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/occurrences:query`
- **Operation ID:** `CalendarService_QueryOccurrences`
- **Tags:** CalendarService

Expands recurring and single events into concrete occurrences over a time
range in the caller's time zone, capped at 5,000 occurrences.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [QueryOccurrencesRequest](../models/QueryOccurrencesRequest.md)

Request for QueryOccurrences.

- **`rangeEndTime` (required)**: `string`, format: `date-time`

  Required. Exclusive window end instant (must be strictly after `range_start_time`).
- **`rangeStartTime` (required)**: `string`, format: `date-time`

  Required. Inclusive window start instant.
- **`calendars`**: `array of string`

  Optional. Calendar resource names (`calendars/{calendar}`) to include.
  When empty, queries all readable visible calendars.
- **`includeHiddenCalendars`**: `boolean`

  Optional. When true and `calendars` is empty, also includes hidden calendars (`visible = false`).
- **`query`**: `string`

  Optional. Case-insensitive text filter matched against summary, description, location, and categories.
- **`viewerTimeZone`**: `string`

  Optional. Viewer IANA time zone identifier used for floating all-day dates. Defaults to `UTC`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [QueryOccurrencesResponse](../models/QueryOccurrencesResponse.md)

Response for QueryOccurrences.

- **`occurrences`**: array of [CalendarOccurrence](../models/CalendarOccurrence.md)

  Expanded occurrences sorted chronologically by start time.
- **`truncated`**: `boolean`

  Whether expansion hit the 5,000 occurrence safety cap and truncated remaining results.
