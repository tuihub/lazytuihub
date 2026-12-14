# POST /api/plugins/lazytuihub.plugin.tuihub.audio/v1/connections:connectAudioAccount

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/connections:connectAudioAccount`
- **Operation ID:** `AudioService_ConnectAudioAccount`
- **Tags:** AudioService

Connects an online audio account provider and synchronizes its collection.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ConnectAudioAccountRequest](../models/ConnectAudioAccountRequest.md)

Request for ConnectAudioAccount.

- **`providerId` (required)**: `string`

  Required. Online audio account provider identifier.
- **`secret`**: `string`

  Optional. Credential or API token when required by the provider.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ConnectAudioAccountResponse](../models/ConnectAudioAccountResponse.md)

Response for ConnectAudioAccount.

- **`connection`**: [AudioOriginInfo](../models/AudioOriginInfo.md), readOnly

  Output only. Connected audio account summary.
- **`syncedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of audio works synchronized during connect.
