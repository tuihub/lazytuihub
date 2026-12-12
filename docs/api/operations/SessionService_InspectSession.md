# GET /api/v1/sessions:inspectSession

- **Method:** `GET`
- **Path:** `/api/v1/sessions:inspectSession`
- **Operation ID:** `SessionService_InspectSession`
- **Tags:** SessionService

Inspects the bearer session presented with this request. The response never
includes credentials. Clients can use this read to verify a saved session
or reconnect without repeating an action whose result is unknown.

## Effective servers

- `/`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectSessionResponse](../models/InspectSessionResponse.md)

Response for InspectSession.

- **`account`**: `string`, readOnly

  Output only. The selected account ID. The user's personal account is used
  when the X-LazyTuiHub-Account header is absent.
- **`expireTime`**: `string`, format: `date-time`, readOnly

  Output only. Time at which this session expires.
- **`grants`**: array of [SessionGrant](../models/SessionGrant.md), readOnly

  Output only. Explicit resource grants for the selected account.
- **`ownsAccount`**: `boolean`, readOnly

  Output only. Whether the user owns the selected account. An account owner
  also has read-write access to that account's plugin data.
- **`username`**: `string`, readOnly

  Output only. The authenticated user's sign-in name.
