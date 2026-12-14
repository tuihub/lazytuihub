# GalleryItemSummary

**Type:** `object`

Card-level summary of a single gallery item or multi-page set.

- **`aspectBucket`**: `string`, readOnly

  Output only. Aspect ratio bucket of the cover page.
- **`captureTime`**: `string`, format: `date-time`, readOnly

  Output only. Reliable capture timestamp when extracted from metadata.
- **`category`**: `string`, readOnly

  Output only. Open category label (for example `Artwork`, `Screenshot`).
- **`createTime`**: `string`, format: `date-time`, readOnly

  Output only. Timestamp when the item was first indexed.
- **`creator`**: `string`, readOnly

  Output only. Resolved creator or artist name, if known.
- **`dominantColor`**: `string`, readOnly

  Output only. Dominant hex color (`#RRGGBB`) of the cover page.
- **`externalHint`**: `string`, readOnly

  Output only. Unverified external hint (for example `steam:324160`).
- **`favorite`**: `boolean`, readOnly

  Output only. Whether this item is favorited.
- **`format`**: `string`, readOnly

  Output only. Image format of the cover page (`png`, `jpeg`, `webp`, etc.).
- **`gameId`**: `string`, readOnly

  Output only. Linked game identifier, if assigned.
- **`gameTitle`**: `string`, readOnly

  Output only. Linked game title, if assigned.
- **`hasLocal`**: `boolean`, readOnly

  Output only. Whether at least one present local file exists.
- **`hasOnline`**: `boolean`, readOnly

  Output only. Whether at least one present online account observation exists.
- **`height`**: `integer`, format: `int32`, readOnly

  Output only. Cover page height in pixels.
- **`id`**: `string`, readOnly

  Output only. Stable gallery item identifier.
- **`matchedPageIndex`**: `integer`, format: `int32`, readOnly

  Output only. Zero-based page index that produced the best spatial color
  match when `color_grid` is active (`0` otherwise).
- **`needsMatch`**: `boolean`, readOnly

  Output only. Whether no external catalog snapshot is linked yet.
- **`originalUri`**: `string`, readOnly

  Output only. Signed relative URI for the full-resolution original image.
- **`pageCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of local image pages contained in this item.
- **`present`**: `boolean`, readOnly

  Output only. Whether at least one local or online observation is present.
- **`rating`**: `integer`, format: `int32`, readOnly

  Output only. User rating from 0 (unrated) to 5.
- **`sizeBytes`**: `string`, readOnly

  Output only. File size in bytes of the cover page.
- **`sourceUri`**: `string`, readOnly

  Output only. Resolved source URI or reference link.
- **`tags`**: `array of string`, readOnly

  Output only. Resolved tags assigned to this item.
- **`thumbnailUri`**: `string`, readOnly

  Output only. Signed relative URI for the cached thumbnail image.
- **`title`**: `string`, readOnly

  Output only. Resolved display title.
- **`width`**: `integer`, format: `int32`, readOnly

  Output only. Cover page width in pixels.

**Example:**

```json
{
  "id": "",
  "category": "",
  "title": "",
  "creator": "",
  "sourceUri": "",
  "gameId": "",
  "gameTitle": "",
  "externalHint": "",
  "tags": [
    ""
  ],
  "favorite": true,
  "rating": 1,
  "pageCount": 1,
  "width": 1,
  "height": 1,
  "aspectBucket": "",
  "format": "",
  "sizeBytes": "",
  "dominantColor": "",
  "thumbnailUri": "",
  "originalUri": "",
  "captureTime": "2000-01-01T00:00:00.000Z",
  "createTime": "2000-01-01T00:00:00.000Z",
  "present": true,
  "matchedPageIndex": 1,
  "hasLocal": true,
  "hasOnline": true,
  "needsMatch": true
}
```
