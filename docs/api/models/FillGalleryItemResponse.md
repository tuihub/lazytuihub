# FillGalleryItemResponse

**Type:** `object`

Response for FillGalleryItem.

- **`detail`**: [GalleryItemDetail](../models/GalleryItemDetail.md), readOnly

  Output only. Updated gallery item details after auto-matching.
- **`linkedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of newly linked catalog providers.

**Example:**

```json
{
  "detail": {},
  "linkedCount": 1
}
```
