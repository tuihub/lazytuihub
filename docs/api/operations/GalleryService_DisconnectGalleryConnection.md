# POST /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/connections/{connection}:disconnectGalleryConnection

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/connections/{connection}:disconnectGalleryConnection`
- **Operation ID:** `GalleryService_DisconnectGalleryConnection`
- **Tags:** GalleryService

Disconnects an online gallery account connection and clears its credential.

## Effective servers

- `/`

## Path parameters

- **`connection` (required)**: `string`

  The connection id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [DisconnectGalleryConnectionRequest](../models/DisconnectGalleryConnectionRequest.md)

Request for DisconnectGalleryConnection.

- **`connection` (required)**: `string`

  Required. Connection resource name (`connections/{connection_id}`).

## Responses

### 200 OK

**Content type:** `application/json`

schema: [DisconnectGalleryConnectionResponse](../models/DisconnectGalleryConnectionResponse.md)

Response for DisconnectGalleryConnection.

- **`connection`**: [GalleryOriginInfo](../models/GalleryOriginInfo.md), readOnly

  Output only. Updated connection summary after clearing credentials.
