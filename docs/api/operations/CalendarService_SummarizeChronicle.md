# POST /api/plugins/lazytuihub.plugin.tuihub.calendar/v1/chronicle:summarize

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.calendar/v1/chronicle:summarize`
- **Operation ID:** `CalendarService_SummarizeChronicle`
- **Tags:** CalendarService

Aggregates per-day activity buckets, semantic and importance totals, and
highlighted chronicle entries over a requested date range.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [SummarizeChronicleRequest](../models/SummarizeChronicleRequest.md)

Request for SummarizeChronicle.

- **`rangeEndTime` (required)**: `string`, format: `date-time`

  Required. Exclusive chronicle window end instant.
- **`rangeStartTime` (required)**: `string`, format: `date-time`

  Required. Inclusive chronicle window start instant.
- **`calendars`**: `array of string`

  Optional. Calendar resource names (`calendars/{calendar}`) to include.
- **`highlightLimit`**: `integer`, format: `int32`

  Optional. Maximum number of highlighted milestone and record occurrences to return. Defaults to 200.
- **`includeHiddenCalendars`**: `boolean`

  Optional. When true and `calendars` is empty, also includes hidden calendars.
- **`minImportance`**: `string`, format: `enum`, possible values: `"EVENT_IMPORTANCE_UNSPECIFIED", "LOW", "NORMAL", "HIGH", "LANDMARK"`

  Optional. Minimum importance tier required to include an occurrence.
- **`query`**: `string`

  Optional. Case-insensitive text filter matched against summary, description, location, and categories.
- **`semanticKinds`**: `array`

  Optional. Restricts aggregation to occurrences matching any listed semantic kind.

  **Items:**

  `string`, format: `enum`, possible values: `"EVENT_SEMANTIC_KIND_UNSPECIFIED", "SCHEDULE", "RECORD", "MILESTONE"`
- **`viewerTimeZone`**: `string`

  Optional. Viewer IANA time zone identifier used for day bucketing. Defaults to `UTC`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SummarizeChronicleResponse](../models/SummarizeChronicleResponse.md)

Response for SummarizeChronicle.

- **`dayBuckets`**: array of [ChronicleDayBucket](../models/ChronicleDayBucket.md)

  Non-empty per-day activity buckets sorted by ascending `date`.
- **`highlights`**: array of [CalendarOccurrence](../models/CalendarOccurrence.md)

  Highlighted milestone and record occurrences sorted newest first.
- **`totals`**: [ChronicleTotals](../models/ChronicleTotals.md)

  Aggregated counts across the requested range.
- **`truncated`**: `boolean`

  Whether underlying occurrence expansion hit the 5,000 occurrence safety cap.
