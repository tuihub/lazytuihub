# GalleryPermissions

**Type:** `object`

Effective caller permissions within the gallery plugin.

- **`canEdit`**: `boolean`, readOnly

  Output only. Whether the caller may edit gallery metadata and groups.
- **`canManageOrigins`**: `boolean`, readOnly

  Output only. Whether the caller may scan folders or manage connections.

**Example:**

```json
{
  "canEdit": true,
  "canManageOrigins": true
}
```
