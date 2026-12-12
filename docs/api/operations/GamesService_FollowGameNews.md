# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:followGameNews

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/games/{game}:followGameNews`
- **Operation ID:** `GamesService_FollowGameNews`
- **Tags:** GamesService

Subscribes to active news feeds associated with a specific library game.

## Effective servers

- `/`

## Path parameters

- **`game` (required)**: `string`

  The game id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [FollowGameNewsRequest](../models/FollowGameNewsRequest.md)

Request for FollowGameNews.

- **`game` (required)**: `string`

  Required. Game resource path in the form `games/{game}`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [FollowGameNewsResponse](../models/FollowGameNewsResponse.md)

Response for FollowGameNews.

- **`feeds`**: `array of string`, readOnly

  Output only. Subscribed feed resource names or URIs.
- **`gameId`**: `string`, readOnly

  Output only. Library game identifier whose news feeds were followed.
