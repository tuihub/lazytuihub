# SyncGalleryConnectionResponse

**Type:** `object`

Response for SyncGalleryConnection.

- **`connection`**: [GalleryOriginInfo](../models/GalleryOriginInfo.md), readOnly

  Output only. Updated connection summary.
- **`syncedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of items synchronized.

**Example:**

```json
{
  "connection": {},
  "syncedCount": 1
}
```
