# GalleryCatalogInfo

**Type:** `object`

Descriptor for an active gallery metadata catalog provider.

- **`available`**: `boolean`, readOnly

  Output only. Whether the catalog is currently ready for queries.
- **`displayName`**: `string`, readOnly

  Output only. Human-readable display name.
- **`id`**: `string`, readOnly

  Output only. Provider identifier (for example `danbooru`).
- **`statusText`**: `string`, readOnly

  Output only. Short availability status text.
- **`supportsHashLookup`**: `boolean`, readOnly

  Output only. Whether this catalog supports `md5:<hash>` lookups.

**Example:**

```json
{
  "id": "",
  "displayName": "",
  "available": true,
  "supportsHashLookup": true,
  "statusText": ""
}
```
