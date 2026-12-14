# AudioCatalogInfo

**Type:** `object`

Descriptor and availability status of an installed audio metadata catalog.

- **`available`**: `boolean`, readOnly

  Output only. Whether the catalog is currently ready for queries.
- **`detail`**: `string`, readOnly

  Output only. Diagnostic note or database status summary.
- **`displayName`**: `string`, readOnly

  Output only. Human-readable provider display name.
- **`providerId`**: `string`, readOnly

  Output only. Unique provider identifier (for example `bangumi`, `musicbrainz`).
- **`supportsCodeLookup`**: `boolean`, readOnly

  Output only. Whether this catalog supports `catno:<code>` auto-lookup.

**Example:**

```json
{
  "providerId": "",
  "displayName": "",
  "available": true,
  "detail": "",
  "supportsCodeLookup": true
}
```
