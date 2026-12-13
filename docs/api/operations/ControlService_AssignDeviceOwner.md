# POST /api/v1/access:assignDeviceOwner

- **Method:** `POST`
- **Path:** `/api/v1/access:assignDeviceOwner`
- **Operation ID:** `ControlService_AssignDeviceOwner`
- **Tags:** ControlService

Assigns or updates the owner user of a cluster device identifier.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [AssignDeviceOwnerRequest](../models/AssignDeviceOwnerRequest.md)

Request for AssignDeviceOwner.

- **`device` (required)**: `string`

  Required. Cluster device identifier to assign.
- **`username` (required)**: `string`

  Required. Login username of the user who will own the device.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [AssignDeviceOwnerResponse](../models/AssignDeviceOwnerResponse.md)

Response for AssignDeviceOwner.

- **`device`**: [ManagedDeviceInfo](../models/ManagedDeviceInfo.md), readOnly

  Output only. Updated device ownership record.
