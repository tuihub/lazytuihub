# GET /api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:suggestCandidates

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:suggestCandidates`
- **Operation ID:** `GamesService_SuggestCandidates`
- **Tags:** GamesService

Suggests matching external catalog candidates for an existing library game.

## Effective servers

- `/`

## Path parameters

- **`game` (required)**: `string`

  The game id.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SuggestCandidatesResponse](../models/SuggestCandidatesResponse.md)

Response for SuggestCandidates.

- **`candidates`**: array of [CatalogCandidate](../models/CatalogCandidate.md), readOnly

  Output only. Cross-provider catalog identifiers suggested for the game.
