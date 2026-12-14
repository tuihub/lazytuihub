# POST /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items/{item}:splitGalleryItem

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items/{item}:splitGalleryItem`
- **Operation ID:** `GalleryService_SplitGalleryItem`
- **Tags:** GalleryService

Splits a multi-page artwork set back into individual single-image items.

## Effective servers

- `/`

## Path parameters

- **`item` (required)**: `string`

  The item id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [SplitGalleryItemRequest](../models/SplitGalleryItemRequest.md)

Request for SplitGalleryItem.

- **`item` (required)**: `string`

  Required. Multi-page item resource name (`items/{item_id}`).

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SplitGalleryItemResponse](../models/SplitGalleryItemResponse.md)

Response for SplitGalleryItem.

- **`items`**: array of [GalleryItemSummary](../models/GalleryItemSummary.md), readOnly

  Output only. Resulting individual single-image item summaries.
