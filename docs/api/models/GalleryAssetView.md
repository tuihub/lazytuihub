# GalleryAssetView

**Type:** `object`

Individual local image page inside a gallery item.

- **`aspectBucket`**: `string`, readOnly

  Output only. Aspect ratio bucket (`landscape`, `ultrawide`, `portrait`,
  `square`).
- **`caption`**: `string`, readOnly

  Output only. Optional caption (for example from Steam `screenshots.vdf`).
- **`captureTime`**: `string`, format: `date-time`, readOnly

  Output only. Reliable capture timestamp, if available.
- **`dominantColor`**: `string`, readOnly

  Output only. Dominant hex color (`#RRGGBB`).
- **`format`**: `string`, readOnly

  Output only. Image format identifier.
- **`height`**: `integer`, format: `int32`, readOnly

  Output only. Image height in pixels.
- **`id`**: `string`, readOnly

  Output only. Unique asset identifier.
- **`md5`**: `string`, readOnly

  Output only. MD5 content digest in lowercase hex for hash-based catalog matching.
- **`observations`**: array of [GalleryObservationView](../models/GalleryObservationView.md), readOnly

  Output only. Physical file observations pointing to this content asset.
- **`originalUri`**: `string`, readOnly

  Output only. Signed relative URI for the full-resolution original.
- **`pageIndex`**: `integer`, format: `int32`, readOnly

  Output only. Zero-based page index within the owning item.
- **`sha256`**: `string`, readOnly

  Output only. SHA-256 content digest in lowercase hex.
- **`sizeBytes`**: `string`, readOnly

  Output only. Image file size in bytes.
- **`thumbnailUri`**: `string`, readOnly

  Output only. Signed relative URI for the cached thumbnail.
- **`width`**: `integer`, format: `int32`, readOnly

  Output only. Image width in pixels.

**Example:**

```json
{
  "id": "",
  "pageIndex": 1,
  "sha256": "",
  "width": 1,
  "height": 1,
  "aspectBucket": "",
  "format": "",
  "sizeBytes": "",
  "dominantColor": "",
  "caption": "",
  "thumbnailUri": "",
  "originalUri": "",
  "captureTime": "2000-01-01T00:00:00.000Z",
  "observations": [
    {}
  ],
  "md5": ""
}
```
