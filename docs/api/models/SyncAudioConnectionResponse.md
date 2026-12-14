# SyncAudioConnectionResponse

**Type:** `object`

Response for SyncAudioConnection.

- **`connection`**: [AudioOriginInfo](../models/AudioOriginInfo.md), readOnly

  Output only. Updated connection summary.
- **`syncedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of audio works synchronized.

**Example:**

```json
{
  "connection": {},
  "syncedCount": 1
}
```
