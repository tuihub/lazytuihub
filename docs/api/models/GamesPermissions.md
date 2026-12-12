# GamesPermissions

**Type:** `object`

Effective caller permissions within the game library.

- **`canAdd`**: `boolean`, readOnly

  Output only. Whether the caller may add games to the library.
- **`canManageSources`**: `boolean`, readOnly

  Output only. Whether the caller may bind, sync, scan, or disconnect
  sources.
- **`canViewSources`**: `boolean`, readOnly

  Output only. Whether the caller may inspect connections and scan origins.

**Example:**

```json
{
  "canAdd": true,
  "canViewSources": true,
  "canManageSources": true
}
```
