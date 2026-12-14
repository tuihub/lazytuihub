# GET /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items/{item}:inspectGalleryItem

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items/{item}:inspectGalleryItem`
- **Operation ID:** `GalleryService_InspectGalleryItem`
- **Tags:** GalleryService

Returns complete details for one gallery item, including ordered page
assets, catalog links, file/account observations, and field overrides.

## Effective servers

- `/`

## Path parameters

- **`item` (required)**: `string`

  The item id.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectGalleryItemResponse](../models/InspectGalleryItemResponse.md)

Response for InspectGalleryItem.

- **`detail`**: [GalleryItemDetail](../models/GalleryItemDetail.md), readOnly

  Output only. Complete gallery item view including pages, catalog links, and overrides.
