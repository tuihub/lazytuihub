# POST /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/origins/{origin}:removeGalleryOrigin

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/origins/{origin}:removeGalleryOrigin`
- **Operation ID:** `GalleryService_RemoveGalleryOrigin`
- **Tags:** GalleryService

Removes a local folder origin or connection while preserving curated
gallery metadata.

## Effective servers

- `/`

## Path parameters

- **`origin` (required)**: `string`

  The origin id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [RemoveGalleryOriginRequest](../models/RemoveGalleryOriginRequest.md)

Request for RemoveGalleryOrigin.

- **`origin` (required)**: `string`

  Required. Origin resource name (`origins/{origin_id}`).

## Responses

### 200 OK

**Content type:** `application/json`

schema: [RemoveGalleryOriginResponse](../models/RemoveGalleryOriginResponse.md)

Response for RemoveGalleryOrigin.

- **`originId`**: `string`, readOnly

  Output only. Identifier of the removed origin.
