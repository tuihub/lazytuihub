# GalleryCatalogHit

**Type:** `object`

Candidate hit returned when searching an active gallery catalog provider.

- **`captureTime`**: `string`, format: `date-time`, readOnly

  Output only. Creation or publication timestamp, if available.
- **`category`**: `string`, readOnly

  Output only. Suggested category label.
- **`contentMd5`**: `string`, readOnly

  Output only. Lowercase MD5 hash reported by the catalog, if available.
- **`creator`**: `string`, readOnly

  Output only. Creator or artist name.
- **`externalId`**: `string`, readOnly

  Output only. Provider-scoped external identifier.
- **`provider`**: `string`, readOnly

  Output only. Catalog provider identifier.
- **`sourceUri`**: `string`, readOnly

  Output only. Canonical source URL.
- **`summary`**: `string`, readOnly

  Output only. Optional summary text.
- **`tags`**: `array of string`, readOnly

  Output only. Tags provided by the catalog.
- **`title`**: `string`, readOnly

  Output only. Display title.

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
  "captureTime": "2000-01-01T00:00:00.000Z",
  "contentMd5": ""
}
```
