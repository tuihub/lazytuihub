# GET /api/v1/workspace:query

- **Method:** `GET`
- **Path:** `/api/v1/workspace:query`
- **Operation ID:** `ControlService_QueryWorkspace`
- **Tags:** ControlService

Queries active plugin search providers for items visible to the caller in
the current workspace account.

## Effective servers

- `/`

## Query parameters

- **`query`**: `string`

  Optional. Search text forwarded to active plugin search providers.
- **`limitPerPlugin`**: `integer`, format: `int32`

  Optional. Maximum number of hits requested per active plugin. Defaults to
  8 and is clamped server-side.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [QueryWorkspaceResponse](../models/QueryWorkspaceResponse.md)

Response for QueryWorkspace.

- **`hits`**: array of [WorkspaceSearchHit](../models/WorkspaceSearchHit.md), readOnly

  Output only. Aggregated search hits across active plugins visible to the
  caller.
