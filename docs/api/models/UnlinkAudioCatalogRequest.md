# UnlinkAudioCatalogRequest

**Type:** `object`

Request for UnlinkAudioCatalog.

- **`providerId` (required)**: `string`

  Required. Catalog provider identifier.
- **`work` (required)**: `string`

  Required. Work resource name (`works/{work_id}`).
- **`externalId`**: `string`

  Optional. Specific external entry identifier within the provider.

**Example:**

```json
{
  "work": "",
  "providerId": "",
  "externalId": ""
}
```
