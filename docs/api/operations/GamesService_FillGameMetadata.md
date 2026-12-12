# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:fillGameMetadata

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:fillGameMetadata`
- **Operation ID:** `GamesService_FillGameMetadata`
- **Tags:** GamesService

Automatically links unambiguous offline catalog matches for a game and
returns the number of newly linked providers along with updated details.

## Effective servers

- `/`

## Path parameters

- **`game` (required)**: `string`

  The game id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [FillGameMetadataRequest](../models/FillGameMetadataRequest.md)

Request for FillGameMetadata.

- **`game` (required)**: `string`

  Required. Game resource path in the form `games/{game}`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [FillGameMetadataResponse](../models/FillGameMetadataResponse.md)

Response for FillGameMetadata.

- **`game`**: [GameDetail](../models/GameDetail.md), readOnly

  Output only. Updated game details after enrichment.
- **`gameId`**: `string`, readOnly

  Output only. Library game identifier that was enriched.
- **`linkedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of catalog providers newly linked during this call.
