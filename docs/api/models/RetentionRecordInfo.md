# RetentionRecordInfo

**Type:** `object`

Persisted state of one explicitly delegated retention target.

- **`enabled`**: `boolean`, readOnly

  Output only. Whether automatic cleanup is enabled for this target.
- **`lastCleanTime`**: `string`, format: `date-time`, readOnly

  Output only. Timestamp of the most recent cleanup run, if any.
- **`lastDeletedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of expired records deleted during the last cleanup.
- **`lastError`**: `string`, readOnly

  Output only. Error recorded during the last cleanup attempt, if any.
- **`owner`**: `string`, readOnly

  Output only. Plugin identifier owning the delegated table.
- **`requirement`**: [DaoRequirementInfo](../models/DaoRequirementInfo.md), readOnly

  Output only. DAO requirement backing this retention target.
- **`table`**: [DaoTableInfo](../models/DaoTableInfo.md), readOnly

  Output only. Target table identity.

**Example:**

```json
{
  "owner": "",
  "requirement": {},
  "table": {},
  "enabled": true,
  "lastCleanTime": "2000-01-01T00:00:00.000Z",
  "lastDeletedCount": 1,
  "lastError": ""
}
```
