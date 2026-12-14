# POST /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items/{item}:editGalleryItem

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/items/{item}:editGalleryItem`
- **Operation ID:** `GalleryService_EditGalleryItem`
- **Tags:** GalleryService

Updates personal metadata overrides, linked game reference, tags, favorite
flag, and rating for one gallery item.

## Effective servers

- `/`

## Path parameters

- **`item` (required)**: `string`

  The item id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [EditGalleryItemRequest](../models/EditGalleryItemRequest.md)

Request for EditGalleryItem.

- **`item` (required)**: `string`

  Required. Item resource name (`items/{item_id}`).
- **`category`**: `string`

  Optional. Updated open category override (for example `Artwork`, `Screenshot`).
- **`creator`**: `string`

  Optional. Updated creator or artist name override.
- **`favorite`**: `boolean`

  Optional. Updated favorite flag.
- **`gameId`**: `string`

  Optional. Linked game identifier (empty clears link when
  `update_game_link` is true).
- **`gameTitle`**: `string`

  Optional. Linked game display title.
- **`notes`**: `string`

  Optional. Updated personal notes.
- **`rating`**: `integer`, format: `int32`

  Optional. Updated rating from 0 to 5.
- **`sourceUri`**: `string`

  Optional. Updated source URI override.
- **`tags`**: `array of string`

  Optional. Replacement tag list when `update_tags` is true.
- **`title`**: `string`

  Optional. Updated display title override.
- **`updateFavorite`**: `boolean`

  Optional. Whether to update the favorite flag.
- **`updateGameLink`**: `boolean`

  Optional. Whether to replace the linked game fields.
- **`updateNotes`**: `boolean`

  Optional. Whether to update notes.
- **`updateRating`**: `boolean`

  Optional. Whether to update the rating.
- **`updateTags`**: `boolean`

  Optional. Whether to replace the item's tag list.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [EditGalleryItemResponse](../models/EditGalleryItemResponse.md)

Response for EditGalleryItem.

- **`detail`**: [GalleryItemDetail](../models/GalleryItemDetail.md), readOnly

  Output only. Updated gallery item details.
