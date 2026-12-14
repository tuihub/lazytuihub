# POST /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/connections/{connection}:syncGalleryConnection

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/connections/{connection}:syncGalleryConnection`
- **Operation ID:** `GalleryService_SyncGalleryConnection`
- **Tags:** GalleryService

Synchronizes a connected gallery folder or online account.

## Effective servers

- `/`

## Path parameters

- **`connection` (required)**: `string`

  The connection id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [SyncGalleryConnectionRequest](../models/SyncGalleryConnectionRequest.md)

Request for SyncGalleryConnection.

- **`connection` (required)**: `string`

  Required. Connection resource name (`connections/{connection_id}`).

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SyncGalleryConnectionResponse](../models/SyncGalleryConnectionResponse.md)

Response for SyncGalleryConnection.

- **`connection`**: [GalleryOriginInfo](../models/GalleryOriginInfo.md), readOnly

  Output only. Updated connection summary.
- **`syncedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of items synchronized.
