# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/connections/{connection}:syncConnection

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/connections/{connection}:syncConnection`
- **Operation ID:** `GamesService_SyncConnection`
- **Tags:** GamesService

Synchronizes owned games and activity from an active account connection.

## Effective servers

- `/`

## Path parameters

- **`connection` (required)**: `string`

  The connection id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [SyncConnectionRequest](../models/SyncConnectionRequest.md)

Request for SyncConnection.

- **`connection` (required)**: `string`

  Required. Connection resource path in the form `connections/{connection}`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SyncConnectionResponse](../models/SyncConnectionResponse.md)

Response for SyncConnection.

- **`connectionId`**: `string`, readOnly

  Output only. Synchronized connection identifier.
- **`syncedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of games synchronized from the provider.
