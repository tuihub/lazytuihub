# GET /api/v1/workspace:inspectWorkspaceStatus

- **Method:** `GET`
- **Path:** `/api/v1/workspace:inspectWorkspaceStatus`
- **Operation ID:** `ControlService_InspectWorkspaceStatus`
- **Tags:** ControlService

Reports whether access control is enabled and identifies this cluster
instance. This read endpoint is accessible before sign-in so clients can
determine whether bearer authentication is required.

## Effective servers

- `/`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectWorkspaceStatusResponse](../models/InspectWorkspaceStatusResponse.md)

Response for InspectWorkspaceStatus.

- **`accessEnabled`**: `boolean`, readOnly

  Output only. Whether bearer access control is enabled on this host.
- **`authDescriptor`**: [ClientAuthDescriptorInfo](../models/ClientAuthDescriptorInfo.md), readOnly

  Output only. Client authentication descriptor for the active auth provider.
- **`clusterId`**: `string`, readOnly

  Output only. The configured cluster identity of this host instance.
- **`permissionProviderId`**: `string`, readOnly

  Output only. Active permission provider identifier on this host.
