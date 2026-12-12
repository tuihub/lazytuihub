# SearchCatalogResponse

**Type:** `object`

Response for SearchCatalog.

- **`items`**: array of [GameMetadata](../models/GameMetadata.md), readOnly

  Output only. Matching catalog metadata entries.
- **`nextPageToken`**: `string`, readOnly

  Output only. Continuation token for the next page, or empty when complete.

**Example:**

```json
{
  "items": [
    {}
  ],
  "nextPageToken": ""
}
```
