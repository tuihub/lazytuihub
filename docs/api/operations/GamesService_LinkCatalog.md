# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:linkCatalog

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:linkCatalog`
- **Operation ID:** `GamesService_LinkCatalog`
- **Tags:** GamesService

Links an external catalog record to a game and returns the updated game
details.

## Effective servers

- `/`

## Path parameters

- **`game` (required)**: `string`

  The game id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [LinkCatalogRequest](../models/LinkCatalogRequest.md)

Request for LinkCatalog.

- **`game` (required)**: `string`

  Required. Game resource path in the form `games/{game}`.
- **`provider` (required)**: `string`

  Required. Catalog provider identifier.
- **`sourceId` (required)**: `string`

  Required. Provider-scoped catalog entry identifier.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [LinkCatalogResponse](../models/LinkCatalogResponse.md)

Response for LinkCatalog.

- **`game`**: [GameDetail](../models/GameDetail.md), readOnly

  Output only. Updated game details after linking the catalog record.
