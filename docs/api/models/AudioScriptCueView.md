# AudioScriptCueView

**Type:** `object`

Single timed cue or paragraph line from a script or lyrics file.

- **`cueEnd`**: `string`, pattern: `^-?(?:0|[1-9][0-9]{0,11})(?:\.[0-9]{1,9})?s$`, readOnly

  Output only. Optional cue end position relative to the track start.
- **`cueStart`**: `string`, pattern: `^-?(?:0|[1-9][0-9]{0,11})(?:\.[0-9]{1,9})?s$`, readOnly

  Output only. Cue start position relative to the track start.
- **`text`**: `string`, readOnly

  Output only. Spoken dialogue or lyric text.

**Example:**

```json
{
  "cueStart": "",
  "cueEnd": "",
  "text": ""
}
```
