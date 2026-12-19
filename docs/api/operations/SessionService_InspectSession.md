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

- **`expireTime`**: `string`, format: `date-time`, readOnly

  Output only. Time at which this session expires.
- **`grants`**: array of [SessionGrant](../models/SessionGrant.md), readOnly

  Output only. Explicit resource grants for the selected space.
- **`managesSpace`**: `boolean`, readOnly

  Output only. Whether the user holds Manage access on the selected space.
- **`maxMode`**: `string`, readOnly

  Output only. Effective permission mode ceiling enforced for this
  credential, such as `all` or `read`.
- **`principalId`**: `string`, readOnly

  Output only. Stable principal identifier of the authenticated subject.
- **`space`**: `string`, readOnly

  Output only. The selected space ID. The user's default space is used
  when the X-LazyTuiHub-Space header is absent.
- **`username`**: `string`, readOnly

  Output only. The authenticated user's sign-in name.
