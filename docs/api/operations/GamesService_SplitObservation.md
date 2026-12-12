# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/observations:splitObservation

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/observations:splitObservation`
- **Operation ID:** `GamesService_SplitObservation`
- **Tags:** GamesService

Splits an availability observation out into a new personal library game.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [SplitObservationRequest](../models/SplitObservationRequest.md)

Request for SplitObservation.

- **`connection` (required)**: `string`

  Required. Origin identifier that recorded the observation.
- **`evidence` (required)**: `string`

  Required. Source identifier or evidence key of the observation.
- **`title` (required)**: `string`

  Required. Title for the newly created library game entry.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SplitObservationResponse](../models/SplitObservationResponse.md)

Response for SplitObservation.

- **`entry`**: [GameEntry](../models/GameEntry.md), readOnly

  Output only. Newly created library game entry owning the split observation.
