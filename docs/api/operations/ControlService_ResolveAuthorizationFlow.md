# POST /api/v1/authorizations:resolveAuthorizationFlow

- **Method:** `POST`
- **Path:** `/api/v1/authorizations:resolveAuthorizationFlow`
- **Operation ID:** `ControlService_ResolveAuthorizationFlow`
- **Tags:** ControlService

Approves, denies, or cancels a pending authorization flow.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ResolveAuthorizationFlowRequest](../models/ResolveAuthorizationFlowRequest.md)

Request for ResolveAuthorizationFlow.

- **`action` (required)**: `string`

  Required. Resolution action: `approve`, `deny`, or `cancel`.
- **`flowId` (required)**: `string`

  Required. Identifier of the pending authorization flow to resolve.
- **`note`**: `string`

  Optional. Human-readable note explaining the decision.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ResolveAuthorizationFlowResponse](../models/ResolveAuthorizationFlowResponse.md)

Response for ResolveAuthorizationFlow.

- **`flow`**: [AuthorizationFlowInfo](../models/AuthorizationFlowInfo.md), readOnly

  Output only. Updated authorization flow record after applying the decision.
