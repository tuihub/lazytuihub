# POST /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items:group

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items:group`
- **Operation ID:** `GalleryService_GroupGalleryItems`
- **Tags:** GalleryService

Merges multiple gallery items into a single multi-page artwork set.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [GroupGalleryItemsRequest](../models/GroupGalleryItemsRequest.md)

Request for GroupGalleryItems.

- **`itemIds` (required)**: `array of string`

  Required. Ordered list of item identifiers to merge (at least two).
- **`title`**: `string`

  Optional. Title for the merged multi-page artwork set.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [GroupGalleryItemsResponse](../models/GroupGalleryItemsResponse.md)

Response for GroupGalleryItems.

- **`detail`**: [GalleryItemDetail](../models/GalleryItemDetail.md), readOnly

  Output only. Resulting multi-page gallery item details.
