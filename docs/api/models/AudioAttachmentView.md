# AudioAttachmentView

**Type:** `object`

Companion file attached to an audio work (script, booklet, cover, image).

- **`fileUri`**: `string`, readOnly

  Output only. Signed relative URI to fetch or view this attachment.
- **`format`**: `string`, readOnly

  Output only. File extension without dot (`lrc`, `vtt`, `srt`, `txt`, `pdf`).
- **`id`**: `string`, readOnly

  Output only. Unique attachment identifier.
- **`kind`**: `string`, readOnly

  Output only. Attachment role (`script`, `booklet`, `cover`, `image`).
- **`sizeBytes`**: `string`, readOnly

  Output only. File size in bytes.
- **`title`**: `string`, readOnly

  Output only. Display name of the file.
- **`trackId`**: `string`, readOnly

  Output only. Optional matched track identifier for per-track scripts.

**Example:**

```json
{
  "id": "",
  "kind": "",
  "title": "",
  "format": "",
  "trackId": "",
  "sizeBytes": "",
  "fileUri": ""
}
```
