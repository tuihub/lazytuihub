# LinkAudioCatalogRequest

**Type:** `object`

Request for LinkAudioCatalog.

- **`externalId` (required)**: `string`

  Required. External entry identifier within the provider.
- **`providerId` (required)**: `string`

  Required. Catalog provider identifier.
- **`work` (required)**: `string`

  Required. Work resource name (`works/{work_id}`).

**Example:**

```json
{
  "work": "",
  "providerId": "",
  "externalId": ""
}
```
