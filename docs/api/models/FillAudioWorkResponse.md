# FillAudioWorkResponse

**Type:** `object`

Response for FillAudioWork.

- **`detail`**: [AudioWorkDetail](../models/AudioWorkDetail.md), readOnly

  Output only. Updated audio work details after auto-matching.
- **`linkedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of newly linked catalog providers.

**Example:**

```json
{
  "detail": {},
  "linkedCount": 1
}
```
