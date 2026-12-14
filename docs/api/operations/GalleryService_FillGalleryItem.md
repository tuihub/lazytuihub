# POST /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items/{item}:fillGalleryItem

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items/{item}:fillGalleryItem`
- **Operation ID:** `GalleryService_FillGalleryItem`
- **Tags:** GalleryService

Automatically links unambiguous catalog matches using probe observations
and page MD5 digests.

## Effective servers

- `/`

## Path parameters

- **`item` (required)**: `string`

  The item id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [FillGalleryItemRequest](../models/FillGalleryItemRequest.md)

Request for FillGalleryItem.

- **`item` (required)**: `string`

  Required. Item resource name (`items/{item_id}`).

## Responses

### 200 OK

**Content type:** `application/json`

schema: [FillGalleryItemResponse](../models/FillGalleryItemResponse.md)

Response for FillGalleryItem.

- **`detail`**: [GalleryItemDetail](../models/GalleryItemDetail.md), readOnly

  Output only. Updated gallery item details after auto-matching.
- **`linkedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of newly linked catalog providers.
