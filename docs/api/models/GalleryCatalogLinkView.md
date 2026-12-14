# GalleryCatalogLinkView

**Type:** `object`

Linked external catalog metadata snapshot for a gallery item.

- **`category`**: `string`, readOnly

  Output only. Catalog category snapshot.
- **`creator`**: `string`, readOnly

  Output only. Catalog creator snapshot.
- **`externalId`**: `string`, readOnly

  Output only. External record identifier within the provider.
- **`importTime`**: `string`, format: `date-time`, readOnly

  Output only. Timestamp when the catalog snapshot was imported.
- **`provider`**: `string`, readOnly

  Output only. Catalog provider identifier.
- **`sourceUri`**: `string`, readOnly

  Output only. Canonical external link URL.
- **`summary`**: `string`, readOnly

  Output only. Catalog summary or description snapshot.
- **`tags`**: `array of string`, readOnly

  Output only. Catalog tags snapshot.
- **`title`**: `string`, readOnly

  Output only. Catalog title snapshot.

**Example:**

```json
{
  "provider": "",
  "externalId": "",
  "title": "",
  "creator": "",
  "category": "",
  "sourceUri": "",
  "tags": [
    ""
  ],
  "summary": "",
  "importTime": "2000-01-01T00:00:00.000Z"
}
```
