# GET /api/plugins/lazytuihub.plugin.tuihub.audio/v1/attachments/{attachment}:inspectAudioScript

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/attachments/{attachment}:inspectAudioScript`
- **Operation ID:** `AudioService_InspectAudioScript`
- **Tags:** AudioService

Parses and returns timed cue lines or plain text for a companion script
attachment (`.lrc`, `.vtt`, `.srt`, `.txt`).

## Effective servers

- `/`

## Path parameters

- **`attachment` (required)**: `string`

  The attachment id.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectAudioScriptResponse](../models/InspectAudioScriptResponse.md)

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
