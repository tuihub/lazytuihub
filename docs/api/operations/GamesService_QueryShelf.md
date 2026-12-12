# GET /api/plugins/lazytuihub.plugin.tuihub.games/v1/shelf:query

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/shelf:query`
- **Operation ID:** `GamesService_QueryShelf`
- **Tags:** GamesService

Queries the game shelf using optional text, category, provider, scope,
sort order, and connection filters.

## Effective servers

- `/`

## Query parameters

- **`query`**: `string`

  Optional. Case-insensitive substring matching title, aliases, or metadata.
- **`category`**: `string`

  Optional. Category tag filter.
- **`provider`**: `string`

  Optional. Catalog or account provider filter.
- **`scope`**: `string`

  Optional. Scope filter: `All`, `Installed`, `Online`, or `Needs match`.
  Defaults to `All`.
- **`sort`**: `string`

  Optional. Sort mode: `Title`, `Recently played`, or `Most played`. Defaults
  to `Title`.
- **`connection`**: `string`

  Optional. Origin identifier filter restricting results to one connection or
  local scan.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [QueryShelfResponse](../models/QueryShelfResponse.md)

Response for QueryShelf.

- **`items`**: array of [GameShelfItem](../models/GameShelfItem.md), readOnly

  Output only. Filtered and sorted game shelf entries.
