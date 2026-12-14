# POST /api/plugins/lazytuihub.plugin.tuihub.audio/v1/connections/{connection}:disconnectAudioConnection

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/connections/{connection}:disconnectAudioConnection`
- **Operation ID:** `AudioService_DisconnectAudioConnection`
- **Tags:** AudioService

Disconnects an online audio account connection and clears its credential.

## Effective servers

- `/`

## Path parameters

- **`connection` (required)**: `string`

  The connection id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [DisconnectAudioConnectionRequest](../models/DisconnectAudioConnectionRequest.md)

Request for DisconnectAudioConnection.

- **`connection` (required)**: `string`

  Required. Connection resource name (`connections/{connection_id}`).

## Responses

### 200 OK

**Content type:** `application/json`

schema: [DisconnectAudioConnectionResponse](../models/DisconnectAudioConnectionResponse.md)

Response for DisconnectAudioConnection.

- **`connection`**: [AudioOriginInfo](../models/AudioOriginInfo.md), readOnly

  Output only. Updated connection summary after clearing credentials.
