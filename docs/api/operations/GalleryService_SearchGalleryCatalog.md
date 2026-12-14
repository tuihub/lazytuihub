# GET /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/galleryCatalog:search

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/galleryCatalog:search`
- **Operation ID:** `GalleryService_SearchGalleryCatalog`
- **Tags:** GalleryService

Searches an active gallery catalog provider by tag, title, or `md5:<hash>`.

## Effective servers

- `/`

## Query parameters

- **`provider`**: `string`

  Required. Active gallery catalog provider identifier.
- **`query`**: `string`

  Required. Search query string or `md5:<hash>`.
- **`pageSize`**: `integer`, format: `int32`

  Optional. Maximum number of catalog hits to return.
- **`pageToken`**: `string`

  Optional. Page token returned by a previous search call.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SearchGalleryCatalogResponse](../models/SearchGalleryCatalogResponse.md)

Response for SearchGalleryCatalog.

- **`hits`**: array of [GalleryCatalogHit](../models/GalleryCatalogHit.md), readOnly

  Output only. Matching catalog entries.
- **`nextPageToken`**: `string`, readOnly

  Output only. Token to retrieve the next page of hits, if any.
