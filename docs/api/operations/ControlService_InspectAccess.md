# GET /api/v1/access:inspect

- **Method:** `GET`
- **Path:** `/api/v1/access:inspect`
- **Operation ID:** `ControlService_InspectAccess`
- **Tags:** ControlService

Returns access-control management permissions, managed users, device
owners, and outgoing resource grants controllable by the caller.

## Effective servers

- `/`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectAccessResponse](../models/InspectAccessResponse.md)

Response for InspectAccess.

- **`accessEnabled`**: `boolean`, readOnly

  Output only. Whether bearer access control is enabled on this host.
- **`canManageAccountGrants`**: `boolean`, readOnly

  Output only. Whether the caller may manage sharing grants on the active
  account.
- **`canManageDevices`**: `boolean`, readOnly

  Output only. Whether the caller may list and assign cluster device owners.
- **`canManageUsers`**: `boolean`, readOnly

  Output only. Whether the caller may list and create user accounts.
- **`devices`**: array of [ManagedDeviceInfo](../models/ManagedDeviceInfo.md), readOnly

  Output only. Assigned device ownership records visible to the caller.
- **`issuedGrants`**: array of [IssuedGrantInfo](../models/IssuedGrantInfo.md), readOnly

  Output only. Outgoing explicit resource URI grants controllable by the
  caller.
- **`ownedDevices`**: `array of string`, readOnly

  Output only. Cluster device identifiers whose job grants the caller may
  manage.
- **`users`**: array of [ManagedUserInfo](../models/ManagedUserInfo.md), readOnly

  Output only. Registered users visible when `can_manage_users` is true.
