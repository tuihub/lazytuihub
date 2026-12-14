# AudioVariantView

**Type:** `object`

Descriptor for one format or edition variant inside a work.

- **`key`**: `string`, readOnly

  Output only. Normalized variant key (`default`, `wav`, `mp3`, `wav-no-se`).
- **`label`**: `string`, readOnly

  Output only. Human-readable variant label.
- **`lossless`**: `boolean`, readOnly

  Output only. Whether this variant contains lossless audio tracks.
- **`totalDuration`**: `string`, pattern: `^-?(?:0|[1-9][0-9]{0,11})(?:\.[0-9]{1,9})?s$`, readOnly

  Output only. Total duration of tracks in this variant.
- **`trackCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of tracks in this variant.

**Example:**

```json
{
  "key": "",
  "label": "",
  "trackCount": 1,
  "totalDuration": "",
  "lossless": true
}
```
