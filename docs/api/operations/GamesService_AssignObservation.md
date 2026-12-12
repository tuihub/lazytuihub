# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/observations:assignObservation

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/observations:assignObservation`
- **Operation ID:** `GamesService_AssignObservation`
- **Tags:** GamesService

Reassigns a synced or scanned availability observation to another library
game.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [AssignObservationRequest](../models/AssignObservationRequest.md)

Request for AssignObservation.

- **`connection` (required)**: `string`

  Required. Origin identifier that recorded the observation.
- **`evidence` (required)**: `string`

  Required. Source identifier or evidence key of the observation.
- **`gameId` (required)**: `string`

  Required. Target library game identifier to receive the observation.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [AssignObservationResponse](../models/AssignObservationResponse.md)

Response for AssignObservation.

- **`assigned`**: `boolean`, readOnly

  Output only. Whether the observation was reassigned.
