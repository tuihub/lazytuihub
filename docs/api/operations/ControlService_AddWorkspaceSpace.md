# POST /api/v1/workspace:addWorkspaceSpace

- **Method:** `POST`
- **Path:** `/api/v1/workspace:addWorkspaceSpace`
- **Operation ID:** `ControlService_AddWorkspaceSpace`
- **Tags:** ControlService

Creates a new workspace data space owned by the caller or shared across
authorized principals or groups.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [AddWorkspaceSpaceRequest](../models/AddWorkspaceSpaceRequest.md)

Request for AddWorkspaceSpace.

- **`displayName` (required)**: `string`

  Required. Human-readable display name for the new workspace data space.
- **`shared`**: `boolean`

  Optional. When true, creates a shared space without a single owner
  principal.
- **`spaceId`**: `string`

  Optional. Custom lowercase RFC 1034 DNS label identifier for the space.
  Auto-generated when omitted.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [AddWorkspaceSpaceResponse](../models/AddWorkspaceSpaceResponse.md)

Response for AddWorkspaceSpace.

- **`space`**: [SpaceInfo](../models/SpaceInfo.md), readOnly

  Output only. Summary of the newly created workspace data space.
