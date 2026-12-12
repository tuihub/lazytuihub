# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/connections:connectAccount

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/connections:connectAccount`
- **Operation ID:** `GamesService_ConnectAccount`
- **Tags:** GamesService

Starts connecting an external account provider using either a personal
token or an interactive browser authorization flow.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ConnectAccountRequest](../models/ConnectAccountRequest.md)

Request for ConnectAccount.

- **`provider` (required)**: `string`

  Required. Account provider identifier.
- **`personalToken`**: `string`

  Optional. Personal token or API key when required by the provider.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ConnectAccountResponse](../models/ConnectAccountResponse.md)

Response for ConnectAccount.

- **`authorizationUri`**: `string`, readOnly

  Output only. Interactive browser authorization URI when `status` is
  `pending`.
- **`origin`**: [GameOriginInfo](../models/GameOriginInfo.md), readOnly

  Output only. Connected origin details when `status` is `connected`.
- **`pendingId`**: `string`, readOnly

  Output only. Pending flow identifier to poll when `status` is `pending`.
- **`status`**: `string`, readOnly

  Output only. Connection flow outcome, either `connected` or `pending`.
