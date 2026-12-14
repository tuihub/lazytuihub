# POST /api/plugins/lazytuihub.plugin.tuihub.audio/v1/connections/{connection}:syncAudioConnection

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/connections/{connection}:syncAudioConnection`
- **Operation ID:** `AudioService_SyncAudioConnection`
- **Tags:** AudioService

Synchronizes a connected audio folder or online account.

## Effective servers

- `/`

## Path parameters

- **`connection` (required)**: `string`

  The connection id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [SyncAudioConnectionRequest](../models/SyncAudioConnectionRequest.md)

Request for SyncAudioConnection.

- **`connection` (required)**: `string`

  Required. Connection resource name (`connections/{connection_id}`).

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SyncAudioConnectionResponse](../models/SyncAudioConnectionResponse.md)

Response for SyncAudioConnection.

- **`connection`**: [AudioOriginInfo](../models/AudioOriginInfo.md), readOnly

  Output only. Updated connection summary.
- **`syncedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of audio works synchronized.
