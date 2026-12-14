# POST /api/plugins/lazytuihub.plugin.tuihub.audio/v1/works/{work}:linkAudioCatalog

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/works/{work}:linkAudioCatalog`
- **Operation ID:** `AudioService_LinkAudioCatalog`
- **Tags:** AudioService

Imports a catalog entry via the provider workflow and links it to an audio
work.

## Effective servers

- `/`

## Path parameters

- **`work` (required)**: `string`

  The work id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [LinkAudioCatalogRequest](../models/LinkAudioCatalogRequest.md)

Request for LinkAudioCatalog.

- **`externalId` (required)**: `string`

  Required. External entry identifier within the provider.
- **`providerId` (required)**: `string`

  Required. Catalog provider identifier.
- **`work` (required)**: `string`

  Required. Work resource name (`works/{work_id}`).

## Responses

### 200 OK

**Content type:** `application/json`

schema: [LinkAudioCatalogResponse](../models/LinkAudioCatalogResponse.md)

Response for LinkAudioCatalog.

- **`detail`**: [AudioWorkDetail](../models/AudioWorkDetail.md), readOnly

  Output only. Updated audio work details after linking catalog metadata.
