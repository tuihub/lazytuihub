# SummarizeChronicleRequest

**Type:** `object`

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

**Example:**

```json
{
  "rangeStartTime": "2000-01-01T00:00:00.000Z",
  "rangeEndTime": "2000-01-01T00:00:00.000Z",
  "viewerTimeZone": "",
  "calendars": [
    ""
  ],
  "semanticKinds": [
    "EVENT_SEMANTIC_KIND_UNSPECIFIED"
  ],
  "minImportance": "EVENT_IMPORTANCE_UNSPECIFIED",
  "query": "",
  "includeHiddenCalendars": true,
  "highlightLimit": 1
}
```
