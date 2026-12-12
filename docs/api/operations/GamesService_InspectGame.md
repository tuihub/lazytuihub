# GET /api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:inspectGame

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:inspectGame`
- **Operation ID:** `GamesService_InspectGame`
- **Tags:** GamesService

Returns complete details for one game, including resolved fields, personal
overrides, linked catalog sources, play sessions, and availability records.

## Effective servers

- `/`

## Path parameters

- **`game` (required)**: `string`

  The game id.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectGameResponse](../models/InspectGameResponse.md)

Response for InspectGame.

- **`game`**: [GameDetail](../models/GameDetail.md), readOnly

  Output only. Inspected game details.
