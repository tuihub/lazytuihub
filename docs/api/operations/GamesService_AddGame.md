# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/games:addGame

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/games:addGame`
- **Operation ID:** `GamesService_AddGame`
- **Tags:** GamesService

Adds a personal game entry by title to the current account's library.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [AddGameRequest](../models/AddGameRequest.md)

Request for AddGame.

- **`title` (required)**: `string`

  Required. Display title of the new personal library game.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [AddGameResponse](../models/AddGameResponse.md)

Response for AddGame.

- **`entry`**: [GameEntry](../models/GameEntry.md), readOnly

  Output only. Created library game entry.
