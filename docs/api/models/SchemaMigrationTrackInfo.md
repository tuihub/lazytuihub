# SchemaMigrationTrackInfo

**Type:** `object`

Summary of applied schema migrations for the host or a plugin owner.

- **`appliedCount`**: `integer`, format: `int32`, readOnly

  Output only. Total number of applied migrations recorded for this owner.
- **`lastApplyTime`**: `string`, format: `date-time`, readOnly

  Output only. Timestamp of the most recently applied migration, if any.
- **`latestMigrationId`**: `string`, readOnly

  Output only. Highest applied migration identifier on this track.
- **`ownerId`**: `string`, readOnly

  Output only. Migration track owner identifier (`host` or plugin ID).

**Example:**

```json
{
  "ownerId": "",
  "appliedCount": 1,
  "latestMigrationId": "",
  "lastApplyTime": "2000-01-01T00:00:00.000Z"
}
```
