# AudioWorkSummary

**Type:** `object`

Shelf-level summary of one audio work.

- **`altTitle`**: `string`, readOnly

  Output only. Resolved alternative or localized title.
- **`category`**: `string`, readOnly

  Output only. Open category label (for example `Soundtrack`, `Audio`).
- **`circle`**: `string`, readOnly

  Output only. Circle, label, or studio name.
- **`composer`**: `string`, readOnly

  Output only. Composer or primary artist credit.
- **`coverUri`**: `string`, readOnly

  Output only. Signed relative URI for the work cover image, if available.
- **`createTime`**: `string`, format: `date-time`, readOnly

  Output only. Timestamp when this work was first indexed.
- **`favorite`**: `boolean`, readOnly

  Output only. Whether this work is favorited.
- **`gameId`**: `string`, readOnly

  Output only. Linked game identifier, if assigned.
- **`gameTitle`**: `string`, readOnly

  Output only. Linked game display title, if assigned.
- **`hasLocal`**: `boolean`, readOnly

  Output only. Whether at least one present local folder observation exists.
- **`hasLossless`**: `boolean`, readOnly

  Output only. Whether the preferred variant contains lossless tracks.
- **`hasOnline`**: `boolean`, readOnly

  Output only. Whether at least one present online account observation exists.
- **`hasScript`**: `boolean`, readOnly

  Output only. Whether any companion script attachment exists for this work.
- **`id`**: `string`, readOnly

  Output only. Stable audio work identifier.
- **`needsMatch`**: `boolean`, readOnly

  Output only. Whether no external catalog snapshot is linked yet.
- **`preferredVariant`**: `string`, readOnly

  Output only. Preferred active edition or format variant key.
- **`present`**: `boolean`, readOnly

  Output only. Whether at least one local or online observation is present.
- **`progress`**: [AudioProgressView](../models/AudioProgressView.md), readOnly

  Output only. Latest playback progress for resuming, if any.
- **`rating`**: `integer`, format: `int32`, readOnly

  Output only. User rating from 0 to 5.
- **`releaseCode`**: `string`, readOnly

  Output only. Release or catalog code (for example `KSLA-0001`).
- **`released`**: `string`, readOnly

  Output only. Release date text (YYYY-MM-DD or YYYY).
- **`tags`**: `array of string`, readOnly

  Output only. Resolved tags assigned to this work.
- **`title`**: `string`, readOnly

  Output only. Resolved display title.
- **`totalDuration`**: `string`, pattern: `^-?(?:0|[1-9][0-9]{0,11})(?:\.[0-9]{1,9})?s$`, readOnly

  Output only. Total duration of the preferred variant.
- **`trackCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of tracks in the preferred variant.
- **`variants`**: `array of string`, readOnly

  Output only. Distinct variant keys available in this work.
- **`voiceActors`**: `array of string`, readOnly

  Output only. Voice actors or cast credits.

**Example:**

```json
{
  "id": "",
  "category": "",
  "title": "",
  "altTitle": "",
  "releaseCode": "",
  "circle": "",
  "composer": "",
  "voiceActors": [
    ""
  ],
  "released": "",
  "tags": [
    ""
  ],
  "favorite": true,
  "rating": 1,
  "preferredVariant": "",
  "variants": [
    ""
  ],
  "trackCount": 1,
  "totalDuration": "",
  "hasLossless": true,
  "hasScript": true,
  "coverUri": "",
  "progress": {},
  "present": true,
  "createTime": "2000-01-01T00:00:00.000Z",
  "gameId": "",
  "gameTitle": "",
  "hasLocal": true,
  "hasOnline": true,
  "needsMatch": true
}
```
