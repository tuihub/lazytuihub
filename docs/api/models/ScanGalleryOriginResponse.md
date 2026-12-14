# ScanGalleryOriginResponse

**Type:** `object`

Response for ScanGalleryOrigin.

- **`itemsAffected`**: `integer`, format: `int32`, readOnly

  Output only. Number of gallery items created or updated.
- **`origin`**: [GalleryOriginInfo](../models/GalleryOriginInfo.md), readOnly

  Output only. Updated folder origin summary.
- **`scannedFiles`**: `integer`, format: `int32`, readOnly

  Output only. Number of image files scanned.
- **`unreadablePaths`**: `array of string`, readOnly

  Output only. Subdirectories that could not be read during scanning.

**Example:**

```json
{
  "origin": {},
  "scannedFiles": 1,
  "itemsAffected": 1,
  "unreadablePaths": [
    ""
  ]
}
```
