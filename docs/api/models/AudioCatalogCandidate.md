# AudioCatalogCandidate

**Type:** `object`

Candidate entry returned by an audio metadata catalog provider.

- **`altTitle`**: `string`, readOnly

  Output only. Alternative or localized title.
- **`category`**: `string`, readOnly

  Output only. Suggested category label.
- **`circle`**: `string`, readOnly

  Output only. Circle or label name, if known.
- **`composer`**: `string`, readOnly

  Output only. Composer or primary artist credit, if known.
- **`externalId`**: `string`, readOnly

  Output only. External identifier within the provider.
- **`providerId`**: `string`, readOnly

  Output only. Catalog provider identifier.
- **`releaseCode`**: `string`, readOnly

  Output only. Release or catalog code, if known.
- **`released`**: `string`, readOnly

  Output only. Release date text.
- **`sourceUri`**: `string`, readOnly

  Output only. Canonical web URI of the entry.
- **`summary`**: `string`, readOnly

  Output only. Summary or description text.
- **`title`**: `string`, readOnly

  Output only. Primary title.

**Example:**

```json
{
  "providerId": "",
  "externalId": "",
  "title": "",
  "altTitle": "",
  "sourceUri": "",
  "summary": "",
  "released": "",
  "category": "",
  "releaseCode": "",
  "circle": "",
  "composer": ""
}
```
