# UnlinkCatalogRequest

**Type:** `object`

Request for UnlinkCatalog.

- **`game` (required)**: `string`

  Required. Game resource path in the form `games/{game}`.
- **`provider` (required)**: `string`

  Required. Catalog provider identifier.
- **`sourceId` (required)**: `string`

  Required. Provider-scoped catalog entry identifier.

**Example:**

```json
{
  "game": "",
  "provider": "",
  "sourceId": ""
}
```
