# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/catalog:importCatalogEntry

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/catalog:importCatalogEntry`
- **Operation ID:** `GamesService_ImportCatalogEntry`
- **Tags:** GamesService

Imports a catalog entry as a new library game or links it to an existing
game when `game_id` is supplied.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ImportCatalogEntryRequest](../models/ImportCatalogEntryRequest.md)

Request for ImportCatalogEntry.

- **`provider` (required)**: `string`

  Required. Catalog provider identifier.
- **`sourceId` (required)**: `string`

  Required. Provider-scoped catalog entry identifier.
- **`gameId`**: `string`

  Optional. Existing library game identifier to attach the imported metadata
  to. When omitted, a new game entry is created.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ImportCatalogEntryResponse](../models/ImportCatalogEntryResponse.md)

Response for ImportCatalogEntry.

- **`entry`**: [GameEntry](../models/GameEntry.md), readOnly

  Output only. Created or updated library game entry.
