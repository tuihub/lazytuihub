# GET /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items:query

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items:query`
- **Operation ID:** `GalleryService_QueryGalleryItems`
- **Tags:** GalleryService

Queries gallery items by text, scope, category, creator, tag, aspect ratio
bucket, linked game, connection, 5x5 spatial color sketch, and sort order.

## Effective servers

- `/`

## Query parameters

- **`query`**: `string`

  Optional. Free-text query matching title, category, creator, tags, notes, or game.
- **`scope`**: `string`

  Optional. Mechanism scope filter (`all`, `local`, `online`, `sets`,
  `needs-match`, `favorites`).
- **`creator`**: `string`

  Optional. Filter by creator name.
- **`tag`**: `string`

  Optional. Filter by user or catalog tag.
- **`aspectBucket`**: `string`

  Optional. Filter by aspect ratio bucket (`landscape`, `ultrawide`,
  `portrait`, `square`).
- **`gameId`**: `string`

  Optional. Filter by linked game identifier.
- **`originId`**: `string`

  Optional. Filter by folder origin or account connection identifier.
- **`sort`**: `string`

  Optional. Sort order (`recent`, `captured`, `title`, `rating`, `size`).
- **`colorGrid`**: `string`

  Optional. Compact 25-character 5x5 spatial color query string (row-major;
  `.` for wildcard empty cells, `0`-`9` and `a`-`h` for fixed semantic
  palette slots 0..17). When at least one cell is painted, surviving items
  are filtered by maximum distance cutoff and ordered by composition match.
- **`category`**: `string`

  Optional. Filter by open category label (for example `Artwork`, `Screenshot`).

## Responses

### 200 OK

**Content type:** `application/json`

schema: [QueryGalleryItemsResponse](../models/QueryGalleryItemsResponse.md)

Response for QueryGalleryItems.

- **`items`**: array of [GalleryItemSummary](../models/GalleryItemSummary.md), readOnly

  Output only. Matching gallery item cards.
