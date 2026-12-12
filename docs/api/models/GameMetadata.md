# GameMetadata

**Type:** `object`

Metadata record returned by a catalog search or linked to a library game.

- **`alternativeTitle`**: `string`, readOnly

  Output only. Primary alternative title, if available.
- **`description`**: `string`, readOnly

  Output only. Synopsis or description text, if available.
- **`developers`**: `array of string`, readOnly

  Output only. Developer names listed by the catalog.
- **`externalId`**: `string`, readOnly

  Output only. Provider-scoped catalog entry identifier.
- **`imageUri`**: `string`, readOnly

  Output only. Cover or header artwork URI, if available.
- **`otherTitles`**: `array of string`, readOnly

  Output only. Additional localized or alias titles.
- **`provider`**: `string`, readOnly

  Output only. Catalog provider identifier.
- **`publishers`**: `array of string`, readOnly

  Output only. Publisher names listed by the catalog.
- **`released`**: `string`, readOnly

  Output only. Release date text reported by the catalog, if available.
- **`sourceKind`**: `string`, readOnly

  Output only. Provider-specific record category or source kind, if any.
- **`title`**: `string`, readOnly

  Output only. Primary title recorded by the catalog.
- **`uri`**: `string`, readOnly

  Output only. Canonical web URI for the catalog entry.

**Example:**

```json
{
  "provider": "",
  "externalId": "",
  "title": "",
  "uri": "",
  "description": "",
  "imageUri": "",
  "released": "",
  "alternativeTitle": "",
  "developers": [
    ""
  ],
  "publishers": [
    ""
  ],
  "sourceKind": "",
  "otherTitles": [
    ""
  ]
}
```
