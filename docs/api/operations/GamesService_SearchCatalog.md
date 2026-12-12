# GET /api/plugins/lazytuihub.plugin.tuihub.games/v1/catalog:search

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/catalog:search`
- **Operation ID:** `GamesService_SearchCatalog`
- **Tags:** GamesService

Searches an external or offline game catalog provider by text query.

## Effective servers

- `/`

## Query parameters

- **`provider`**: `string`

  Required. Catalog provider identifier to search.
- **`query`**: `string`

  Required. Search query text.
- **`pageSize`**: `integer`, format: `int32`

  Optional. Maximum number of results to return. Zero returns the provider
  default set.
- **`pageToken`**: `string`

  Optional. Continuation token returned by a previous SearchCatalog call.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SearchCatalogResponse](../models/SearchCatalogResponse.md)

Response for SearchCatalog.

- **`items`**: array of [GameMetadata](../models/GameMetadata.md), readOnly

  Output only. Matching catalog metadata entries.
- **`nextPageToken`**: `string`, readOnly

  Output only. Continuation token for the next page, or empty when complete.
