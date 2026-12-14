# RecordAudioProgressRequest

**Type:** `object`

Request for RecordAudioProgress.

- **`trackId` (required)**: `string`

  Required. Track identifier currently playing.
- **`work` (required)**: `string`

  Required. Work resource name (`works/{work_id}`).
- **`completed`**: `boolean`

  Optional. Whether playback of the work has finished.
- **`position`**: `string`, pattern: `^-?(?:0|[1-9][0-9]{0,11})(?:\.[0-9]{1,9})?s$`

  Optional. Current playback position within the track.
- **`variantKey`**: `string`

  Optional. Variant key currently playing.

**Example:**

```json
{
  "work": "",
  "trackId": "",
  "variantKey": "",
  "position": "",
  "completed": true
}
```
