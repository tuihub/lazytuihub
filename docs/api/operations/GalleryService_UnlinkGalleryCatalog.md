# POST /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items/{item}:unlinkGalleryCatalog

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items/{item}:unlinkGalleryCatalog`
- **Operation ID:** `GalleryService_UnlinkGalleryCatalog`
- **Tags:** GalleryService

Removes a linked catalog snapshot from one gallery item.

## Effective servers

- `/`

## Path parameters

- **`item` (required)**: `string`

  The item id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [UnlinkGalleryCatalogRequest](../models/UnlinkGalleryCatalogRequest.md)

Request for UnlinkGalleryCatalog.

- **`item` (required)**: `string`

  Required. Item resource name (`items/{item_id}`).
- **`provider` (required)**: `string`

  Required. Catalog provider identifier to unlink.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [UnlinkGalleryCatalogResponse](../models/UnlinkGalleryCatalogResponse.md)

Response for UnlinkGalleryCatalog.

- **`detail`**: [GalleryItemDetail](../models/GalleryItemDetail.md), readOnly

  Output only. Updated gallery item details after unlinking.
