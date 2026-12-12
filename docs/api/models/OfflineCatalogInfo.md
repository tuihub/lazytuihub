# OfflineCatalogInfo

**Type:** `object`

Availability status for one offline SQLite catalog database.

- **`available`**: `boolean`, readOnly

  Output only. Whether the catalog database is currently present and usable.
- **`databasePath`**: `string`, readOnly

  Output only. Expected filesystem path of the SQLite catalog database.
- **`providerId`**: `string`, readOnly

  Output only. Catalog provider identifier.

**Example:**

```json
{
  "providerId": "",
  "databasePath": "",
  "available": true
}
```
