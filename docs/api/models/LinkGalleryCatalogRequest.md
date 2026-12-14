# LinkGalleryCatalogRequest

**Type:** `object`

Request for LinkGalleryCatalog.

- **`externalId` (required)**: `string`

  Required. External record identifier in the provider.
- **`item` (required)**: `string`

  Required. Item resource name (`items/{item_id}`).
- **`provider` (required)**: `string`

  Required. Catalog provider identifier.

**Example:**

```json
{
  "item": "",
  "provider": "",
  "externalId": ""
}
```
