# AudioProgressView

**Type:** `object`

Playback resume state for an audio work.

- **`completed`**: `boolean`, readOnly

  Output only. Whether the work was marked completed.
- **`lastPlayTime`**: `string`, format: `date-time`, readOnly

  Output only. Timestamp when playback progress was last updated.
- **`position`**: `string`, pattern: `^-?(?:0|[1-9][0-9]{0,11})(?:\.[0-9]{1,9})?s$`, readOnly

  Output only. Saved playback position within the track.
- **`trackId`**: `string`, readOnly

  Output only. Track identifier last played.
- **`variantKey`**: `string`, readOnly

  Output only. Variant key last played.

**Example:**

```json
{
  "trackId": "",
  "variantKey": "",
  "position": "",
  "completed": true,
  "lastPlayTime": "2000-01-01T00:00:00.000Z"
}
```
