# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/connections/{connection}:disconnectConnection

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/connections/{connection}:disconnectConnection`
- **Operation ID:** `GamesService_DisconnectConnection`
- **Tags:** GamesService

Disconnects a bound account and clears its stored credential while
retaining previously synced library entries.

## Effective servers

- `/`

## Path parameters

- **`connection` (required)**: `string`

  The connection id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [DisconnectConnectionRequest](../models/DisconnectConnectionRequest.md)

Request for DisconnectConnection.

- **`connection` (required)**: `string`

  Required. Connection resource path in the form `connections/{connection}`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [DisconnectConnectionResponse](../models/DisconnectConnectionResponse.md)

Response for DisconnectConnection.

- **`connectionId`**: `string`, readOnly

  Output only. Disconnected connection identifier.
- **`disconnected`**: `boolean`, readOnly

  Output only. Whether the connection was disconnected.
