# QueryOccurrencesRequest

**Type:** `object`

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
- **`minImportance`**: `string`, format: `enum`, possible values: `"EVENT_IMPORTANCE_UNSPECIFIED", "LOW", "NORMAL", "HIGH", "LANDMARK"`

  Optional. Minimum importance tier (`LOW` through `LANDMARK`) required to match.
- **`query`**: `string`

  Optional. Case-insensitive text filter matched against summary, description, location, and categories.
- **`semanticKinds`**: `array`

  Optional. Restricts results to occurrences matching any listed semantic kind.

  **Items:**

  `string`, format: `enum`, possible values: `"EVENT_SEMANTIC_KIND_UNSPECIFIED", "SCHEDULE", "RECORD", "MILESTONE"`
- **`viewerTimeZone`**: `string`

  Optional. Viewer IANA time zone identifier used for floating all-day dates. Defaults to `UTC`.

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
  "includeHiddenCalendars": true
}
```
