# GET /api/v1/capabilities:inspect

- **Method:** `GET`
- **Path:** `/api/v1/capabilities:inspect`
- **Operation ID:** `ControlService_InspectCapabilities`
- **Tags:** ControlService

Lists all interactive capability groups, actions, and typed parameter
definitions available in the workspace.

## Effective servers

- `/`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectCapabilitiesResponse](../models/InspectCapabilitiesResponse.md)

Response for InspectCapabilities.

- **`groups`**: array of [CapabilityGroupInfo](../models/CapabilityGroupInfo.md), readOnly

  Output only. Interactive capability groups registered by host and plugins.
