# InspectDaoResponse

**Type:** `object`

Response for InspectDao.

- **`cleanupNotice`**: `string`, readOnly

  Output only. Notice describing the scope of shared retention cleanup.
- **`migrations`**: array of [SchemaMigrationTrackInfo](../models/SchemaMigrationTrackInfo.md), readOnly

  Output only. Applied schema migration tracks in the workspace database.
- **`retention`**: array of [RetentionTargetView](../models/RetentionTargetView.md), readOnly

  Output only. Registered retention targets managed by the retention runtime.

**Example:**

```json
{
  "cleanupNotice": "",
  "migrations": [
    {}
  ],
  "retention": [
    {}
  ]
}
```
