# GET /api/v1/authorizations:queryAuthorizationFlows

- **Method:** `GET`
- **Path:** `/api/v1/authorizations:queryAuthorizationFlows`
- **Operation ID:** `ControlService_QueryAuthorizationFlows`
- **Tags:** ControlService

Queries in-flight and historical authorization flows visible to the caller.

## Effective servers

- `/`

## Query parameters

- **`status`**: `string`

  Optional. Filter by status: `pending`, `approved`, `denied`, `cancelled`,
  or `expired`.
- **`resourceUriPrefix`**: `string`

  Optional. Filter to flows whose target URI is covered by this prefix URI.
- **`approverPendingOnly`**: `boolean`

  Optional. When true, returns only pending flows the caller can approve.
- **`limit`**: `integer`, format: `int32`

  Optional. Maximum number of flows to return.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [QueryAuthorizationFlowsResponse](../models/QueryAuthorizationFlowsResponse.md)

Response for QueryAuthorizationFlows.

- **`flows`**: array of [AuthorizationFlowInfo](../models/AuthorizationFlowInfo.md), readOnly

  Output only. Matching authorization flows ordered by update time descending.
