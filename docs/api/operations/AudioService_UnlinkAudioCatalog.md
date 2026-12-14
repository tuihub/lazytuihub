# POST /api/plugins/lazytuihub.plugin.tuihub.audio/v1/works/{work}:unlinkAudioCatalog

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/works/{work}:unlinkAudioCatalog`
- **Operation ID:** `AudioService_UnlinkAudioCatalog`
- **Tags:** AudioService

Removes a linked catalog source from an audio work.

## Effective servers

- `/`

## Path parameters

- **`work` (required)**: `string`

  The work id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [UnlinkAudioCatalogRequest](../models/UnlinkAudioCatalogRequest.md)

Request for UnlinkAudioCatalog.

- **`providerId` (required)**: `string`

  Required. Catalog provider identifier.
- **`work` (required)**: `string`

  Required. Work resource name (`works/{work_id}`).
- **`externalId`**: `string`

  Optional. Specific external entry identifier within the provider.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [UnlinkAudioCatalogResponse](../models/UnlinkAudioCatalogResponse.md)

Response for UnlinkAudioCatalog.

- **`detail`**: [AudioWorkDetail](../models/AudioWorkDetail.md), readOnly

  Output only. Updated audio work details after unlinking catalog metadata.
