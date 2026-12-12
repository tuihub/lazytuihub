# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:unlinkCatalog

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:unlinkCatalog`
- **Operation ID:** `GamesService_UnlinkCatalog`
- **Tags:** GamesService

Unlinks an external catalog record from a game and returns the updated game
details.

## Effective servers

- `/`

## Path parameters

- **`game` (required)**: `string`

  The game id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [UnlinkCatalogRequest](../models/UnlinkCatalogRequest.md)

Request for UnlinkCatalog.

- **`game` (required)**: `string`

  Required. Game resource path in the form `games/{game}`.
- **`provider` (required)**: `string`

  Required. Catalog provider identifier.
- **`sourceId` (required)**: `string`

  Required. Provider-scoped catalog entry identifier.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [UnlinkCatalogResponse](../models/UnlinkCatalogResponse.md)

Response for UnlinkCatalog.

- **`game`**: [GameDetail](../models/GameDetail.md), readOnly

  Output only. Updated game details after unlinking the catalog record.
