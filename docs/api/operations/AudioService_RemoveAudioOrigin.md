# POST /api/plugins/lazytuihub.plugin.tuihub.audio/v1/origins/{origin}:removeAudioOrigin

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/origins/{origin}:removeAudioOrigin`
- **Operation ID:** `AudioService_RemoveAudioOrigin`
- **Tags:** AudioService

Removes a local folder origin or connection while preserving curated work
metadata.

## Effective servers

- `/`

## Path parameters

- **`origin` (required)**: `string`

  The origin id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [RemoveAudioOriginRequest](../models/RemoveAudioOriginRequest.md)

Request for RemoveAudioOrigin.

- **`origin` (required)**: `string`

  Required. Origin resource name (`origins/{origin_id}`).

## Responses

### 200 OK

**Content type:** `application/json`

schema: [RemoveAudioOriginResponse](../models/RemoveAudioOriginResponse.md)

Response for RemoveAudioOrigin.

- **`originId`**: `string`, readOnly

  Output only. Identifier of the removed origin.
