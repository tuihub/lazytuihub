# POST /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items/{item}:linkGalleryCatalog

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items/{item}:linkGalleryCatalog`
- **Operation ID:** `GalleryService_LinkGalleryCatalog`
- **Tags:** GalleryService

Imports a catalog entry via the provider workflow and links it to an
existing gallery item.

## Effective servers

- `/`

## Path parameters

- **`item` (required)**: `string`

  The item id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [LinkGalleryCatalogRequest](../models/LinkGalleryCatalogRequest.md)

Request for LinkGalleryCatalog.

- **`externalId` (required)**: `string`

  Required. External record identifier in the provider.
- **`item` (required)**: `string`

  Required. Item resource name (`items/{item_id}`).
- **`provider` (required)**: `string`

  Required. Catalog provider identifier.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [LinkGalleryCatalogResponse](../models/LinkGalleryCatalogResponse.md)

Response for LinkGalleryCatalog.

- **`detail`**: [GalleryItemDetail](../models/GalleryItemDetail.md), readOnly

  Output only. Updated gallery item details after linking.
