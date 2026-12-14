# ScanAudioOriginResponse

**Type:** `object`

Response for ScanAudioOrigin.

- **`origin`**: [AudioOriginInfo](../models/AudioOriginInfo.md), readOnly

  Output only. Updated folder origin summary.
- **`tracksIndexed`**: `integer`, format: `int32`, readOnly

  Output only. Number of audio tracks indexed (including virtual CUE tracks).
- **`unreadablePaths`**: `array of string`, readOnly

  Output only. Subdirectories that could not be read during scanning.
- **`worksAffected`**: `integer`, format: `int32`, readOnly

  Output only. Number of audio works created or updated.

**Example:**

```json
{
  "origin": {},
  "worksAffected": 1,
  "tracksIndexed": 1,
  "unreadablePaths": [
    ""
  ]
}
```
