# FillGameMetadataResponse

**Type:** `object`

Response for FillGameMetadata.

- **`game`**: [GameDetail](../models/GameDetail.md), readOnly

  Output only. Updated game details after enrichment.
- **`gameId`**: `string`, readOnly

  Output only. Library game identifier that was enriched.
- **`linkedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of catalog providers newly linked during this call.

**Example:**

```json
{
  "gameId": "",
  "linkedCount": 1,
  "game": {}
}
```
