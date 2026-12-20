# POST /api/v1/authorizations:initiateAuthorizationFlow

- **Method:** `POST`
- **Path:** `/api/v1/authorizations:initiateAuthorizationFlow`
- **Operation ID:** `ControlService_InitiateAuthorizationFlow`
- **Tags:** ControlService

Initiates an asynchronous authorization flow for a canonical resource URI,
delegated to the active permission provider.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [InitiateAuthorizationFlowRequest](../models/InitiateAuthorizationFlowRequest.md)

Request for InitiateAuthorizationFlow.

- **`mode` (required)**: `string`

  Required. Requested permission mode (`read`, `write`, `read-write`,
  `manage`, or `all`).
- **`resourceUri` (required)**: `string`

  Required. Canonical LazyTuiHub resource URI to request or delegate access
  for.
- **`denied`**: `boolean`

  Optional. When true, requests an explicit deny rule instead of allow.
- **`metadata`**: `object`

  Optional. Provider-specific key-value context passed to the active
  permission provider.

  **Additional properties:**

  `string`
- **`reason`**: `string`

  Optional. Human-readable justification shown to approvers.
- **`subjectKind`**: `string`

  Optional. Target subject category: `principal` (default) or `group`.
- **`targetSubject`**: `string`

  Optional. Target user or group identifier. Omit to request access for the
  current caller.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InitiateAuthorizationFlowResponse](../models/InitiateAuthorizationFlowResponse.md)

Response for InitiateAuthorizationFlow.

- **`flow`**: [AuthorizationFlowInfo](../models/AuthorizationFlowInfo.md), readOnly

  Output only. Resulting authorization flow record and status.
