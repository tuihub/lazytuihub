# ImportCatalogEntryRequest

**Type:** `object`

Request for ImportCatalogEntry.

- **`provider` (required)**: `string`

  Required. Catalog provider identifier.
- **`sourceId` (required)**: `string`

  Required. Provider-scoped catalog entry identifier.
- **`gameId`**: `string`

  Optional. Existing library game identifier to attach the imported metadata
  to. When omitted, a new game entry is created.

**Example:**

```json
{
  "provider": "",
  "sourceId": "",
  "gameId": ""
}
```
