# AudioTrackView

**Type:** `object`

Individual physical or virtual CUE track belonging to an audio work.

- **`artist`**: `string`, readOnly

  Output only. Track performer or artist credit.
- **`bitrateKbps`**: `integer`, format: `int32`, readOnly

  Output only. Audio bitrate in kilobits per second.
- **`clipEnd`**: `string`, pattern: `^-?(?:0|[1-9][0-9]{0,11})(?:\.[0-9]{1,9})?s$`, readOnly

  Output only. End position within the backing stream for CUE virtual tracks.
- **`clipStart`**: `string`, pattern: `^-?(?:0|[1-9][0-9]{0,11})(?:\.[0-9]{1,9})?s$`, readOnly

  Output only. Start position within the backing stream for CUE virtual tracks.
- **`discNumber`**: `integer`, format: `int32`, readOnly

  Output only. Disc number (1-based).
- **`duration`**: `string`, pattern: `^-?(?:0|[1-9][0-9]{0,11})(?:\.[0-9]{1,9})?s$`, readOnly

  Output only. Track duration.
- **`filePath`**: `string`, readOnly

  Output only. Backing file path on disk.
- **`format`**: `string`, readOnly

  Output only. Audio codec or format (`wav`, `flac`, `mp3`, `opus`, etc.).
- **`id`**: `string`, readOnly

  Output only. Unique track identifier.
- **`isCueVirtual`**: `boolean`, readOnly

  Output only. Whether this track is a virtual slice from a `.cue` sheet.
- **`lossless`**: `boolean`, readOnly

  Output only. Whether the track is lossless.
- **`sampleRateHz`**: `integer`, format: `int32`, readOnly

  Output only. Audio sample rate in Hz.
- **`scriptAttachmentId`**: `string`, readOnly

  Output only. Companion script attachment identifier matched to this track,
  if any.
- **`streamUri`**: `string`, readOnly

  Output only. Signed relative URI for HTTP 206 Range audio streaming.
- **`title`**: `string`, readOnly

  Output only. Track title.
- **`trackNumber`**: `integer`, format: `int32`, readOnly

  Output only. Track number within the disc (1-based).
- **`variantKey`**: `string`, readOnly

  Output only. Owning variant key.

**Example:**

```json
{
  "id": "",
  "variantKey": "",
  "discNumber": 1,
  "trackNumber": 1,
  "title": "",
  "artist": "",
  "format": "",
  "bitrateKbps": 1,
  "sampleRateHz": 1,
  "lossless": true,
  "duration": "",
  "isCueVirtual": true,
  "clipStart": "",
  "clipEnd": "",
  "filePath": "",
  "scriptAttachmentId": "",
  "streamUri": ""
}
```
