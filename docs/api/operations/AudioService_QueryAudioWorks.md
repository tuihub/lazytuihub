# GET /api/plugins/lazytuihub.plugin.tuihub.audio/v1/works:query

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/works:query`
- **Operation ID:** `AudioService_QueryAudioWorks`
- **Tags:** AudioService

Queries audio works by text, mechanism scope, open category, circle, voice
actor, tag, connection, game, playlist, and sort order.

## Effective servers

- `/`

## Query parameters

- **`query`**: `string`

  Optional. Free-text query matching title, release code, circle, cast, or
  track titles.
- **`scope`**: `string`

  Optional. Mechanism scope (`all`, `continue`, `local`, `online`,
  `needs-match`, `favorites`).
- **`circle`**: `string`

  Optional. Filter by circle or label name.
- **`voiceActor`**: `string`

  Optional. Filter by voice actor name.
- **`tag`**: `string`

  Optional. Filter by user or catalog tag.
- **`originId`**: `string`

  Optional. Filter by folder origin or account connection identifier.
- **`playlistId`**: `string`

  Optional. Filter to works referenced by a playlist identifier.
- **`sort`**: `string`

  Optional. Sort order (`recent`, `played`, `title`, `rating`, `duration`).
- **`category`**: `string`

  Optional. Filter by open category label (for example `Soundtrack`, `Audio`).
- **`gameId`**: `string`

  Optional. Filter by linked game identifier.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [QueryAudioWorksResponse](../models/QueryAudioWorksResponse.md)

Response for QueryAudioWorks.

- **`works`**: array of [AudioWorkSummary](../models/AudioWorkSummary.md), readOnly

  Output only. Matching audio work summaries.
