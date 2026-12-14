# AudioPermissions

**Type:** `object`

Effective caller permissions within the audio plugin.

- **`canEdit`**: `boolean`, readOnly

  Output only. Whether the caller may edit works, progress, and playlists.
- **`canManageOrigins`**: `boolean`, readOnly

  Output only. Whether the caller may scan folders or manage connections.

**Example:**

```json
{
  "canEdit": true,
  "canManageOrigins": true
}
```
