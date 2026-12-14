# InspectAudioScriptResponse

**Type:** `object`

Response for InspectAudioScript.

- **`attachmentId`**: `string`, readOnly

  Output only. Attachment identifier.
- **`cues`**: array of [AudioScriptCueView](../models/AudioScriptCueView.md), readOnly

  Output only. Ordered script lines or timed cues.
- **`format`**: `string`, readOnly

  Output only. Script file format (`lrc`, `vtt`, `srt`, `txt`).
- **`timed`**: `boolean`, readOnly

  Output only. Whether cues contain timestamps for synchronized highlighting.
- **`title`**: `string`, readOnly

  Output only. Script display title.

**Example:**

```json
{
  "attachmentId": "",
  "title": "",
  "format": "",
  "timed": true,
  "cues": [
    {}
  ]
}
```
