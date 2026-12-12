# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/connections/{connection}:followConnectionNews

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/connections/{connection}:followConnectionNews`
- **Operation ID:** `GamesService_FollowConnectionNews`
- **Tags:** GamesService

Subscribes to news feeds for eligible games discovered through the given
connection.

## Effective servers

- `/`

## Path parameters

- **`connection` (required)**: `string`

  The connection id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [FollowConnectionNewsRequest](../models/FollowConnectionNewsRequest.md)

Request for FollowConnectionNews.

- **`connection` (required)**: `string`

  Required. Connection resource path in the form `connections/{connection}`.
- **`refresh`**: `boolean`

  Optional. Whether to immediately refresh subscribed news feeds. Defaults to
  true when omitted.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [FollowConnectionNewsResponse](../models/FollowConnectionNewsResponse.md)

Response for FollowConnectionNews.

- **`connectionId`**: `string`, readOnly

  Output only. Connection identifier whose news feeds were followed.
- **`followedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of games for which news feeds were subscribed.
