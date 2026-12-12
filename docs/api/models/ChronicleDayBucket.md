# ChronicleDayBucket

**Type:** `object`

Per-day aggregated activity counts for year heatmaps and chronicle summaries.

- **`date`**: `string`, format: `date`

  Viewer-local civil calendar date.
- **`highestImportance`**: `string`, format: `enum`, possible values: `"EVENT_IMPORTANCE_UNSPECIFIED", "LOW", "NORMAL", "HIGH", "LANDMARK"`

  Highest importance tier among occurrences on this date.
- **`milestoneCount`**: `integer`, format: `int32`

  Number of `MILESTONE` occurrences intersecting this date.
- **`recordCount`**: `integer`, format: `int32`

  Number of `RECORD` occurrences intersecting this date.
- **`scheduleCount`**: `integer`, format: `int32`

  Number of `SCHEDULE` occurrences intersecting this date.

**Example:**

```json
{
  "date": "2000-01-01",
  "scheduleCount": 1,
  "recordCount": 1,
  "milestoneCount": 1,
  "highestImportance": "EVENT_IMPORTANCE_UNSPECIFIED"
}
```
