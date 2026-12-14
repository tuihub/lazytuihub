# POST /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/connections:connectGalleryAccount

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/connections:connectGalleryAccount`
- **Operation ID:** `GalleryService_ConnectGalleryAccount`
- **Tags:** GalleryService

Connects an online gallery account provider and synchronizes its items.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ConnectGalleryAccountRequest](../models/ConnectGalleryAccountRequest.md)

Request for ConnectGalleryAccount.

- **`provider` (required)**: `string`

  Required. Account provider identifier (for example `danbooru`).
- **`secret`**: `string`

  Optional. Credential or API token string when required by the provider.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ConnectGalleryAccountResponse](../models/ConnectGalleryAccountResponse.md)

Response for ConnectGalleryAccount.

- **`connection`**: [GalleryOriginInfo](../models/GalleryOriginInfo.md), readOnly

  Output only. Connected account summary.
- **`syncedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of items synchronized during initial connect.
