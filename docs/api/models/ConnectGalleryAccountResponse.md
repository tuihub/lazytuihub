# ConnectGalleryAccountResponse

**Type:** `object`

Response for ConnectGalleryAccount.

- **`connection`**: [GalleryOriginInfo](../models/GalleryOriginInfo.md), readOnly

  Output only. Connected account summary.
- **`syncedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of items synchronized during initial connect.

**Example:**

```json
{
  "connection": {},
  "syncedCount": 1
}
```
