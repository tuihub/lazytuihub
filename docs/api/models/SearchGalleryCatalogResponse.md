# SearchGalleryCatalogResponse

**Type:** `object`

Response for SearchGalleryCatalog.

- **`hits`**: array of [GalleryCatalogHit](../models/GalleryCatalogHit.md), readOnly

  Output only. Matching catalog entries.
- **`nextPageToken`**: `string`, readOnly

  Output only. Token to retrieve the next page of hits, if any.

**Example:**

```json
{
  "hits": [
    {}
  ],
  "nextPageToken": ""
}
```
