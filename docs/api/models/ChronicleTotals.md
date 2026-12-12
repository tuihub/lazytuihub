# ChronicleTotals

**Type:** `object`

Aggregated occurrence counts across a chronicle query range.

- **`highImportanceCount`**: `integer`, format: `int32`

  Total occurrences with `HIGH` importance.
- **`landmarkImportanceCount`**: `integer`, format: `int32`

  Total occurrences with `LANDMARK` importance.
- **`lowImportanceCount`**: `integer`, format: `int32`

  Total occurrences with `LOW` importance.
- **`milestoneCount`**: `integer`, format: `int32`

  Total `MILESTONE` occurrences.
- **`normalImportanceCount`**: `integer`, format: `int32`

  Total occurrences with `NORMAL` importance.
- **`recordCount`**: `integer`, format: `int32`

  Total `RECORD` occurrences.
- **`scheduleCount`**: `integer`, format: `int32`

  Total `SCHEDULE` occurrences.
- **`totalCount`**: `integer`, format: `int32`

  Total expanded occurrences matching the filter.

**Example:**

```json
{
  "totalCount": 1,
  "scheduleCount": 1,
  "recordCount": 1,
  "milestoneCount": 1,
  "lowImportanceCount": 1,
  "normalImportanceCount": 1,
  "highImportanceCount": 1,
  "landmarkImportanceCount": 1
}
```
