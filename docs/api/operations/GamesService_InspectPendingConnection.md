# GET /api/plugins/lazytuihub.plugin.tuihub.games/v1/pendingConnections/{pendingConnection}:inspectPendingConnection

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/pendingConnections/{pendingConnection}:inspectPendingConnection`
- **Operation ID:** `GamesService_InspectPendingConnection`
- **Tags:** GamesService

Polls the status of a pending interactive browser sign-in flow.

## Effective servers

- `/`

## Path parameters

- **`pendingConnection` (required)**: `string`

  The pendingConnection id.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectPendingConnectionResponse](../models/InspectPendingConnectionResponse.md)

Response for InspectPendingConnection.

- **`error`**: `string`, readOnly

  Output only. Failure diagnostic when `status` is `failed`.
- **`origin`**: [GameOriginInfo](../models/GameOriginInfo.md), readOnly

  Output only. Connected origin details when `status` is `connected`.
- **`status`**: `string`, readOnly

  Output only. Current flow state: `pending`, `connected`, or `failed`.
