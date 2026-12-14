# SearchAudioCatalogResponse

**Type:** `object`

Response for SearchAudioCatalog.

- **`candidates`**: array of [AudioCatalogCandidate](../models/AudioCatalogCandidate.md), readOnly

  Output only. Matching catalog metadata candidates.
- **`nextPageToken`**: `string`, readOnly

  Output only. Token to retrieve the next page of results, if any.

**Example:**

```json
{
  "candidates": [
    {}
  ],
  "nextPageToken": ""
}
```
