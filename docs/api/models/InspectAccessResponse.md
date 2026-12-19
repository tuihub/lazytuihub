# InspectAccessResponse

**Type:** `object`

Response for InspectAccess.

- **`accessEnabled`**: `boolean`, readOnly

  Output only. Whether bearer access control is enabled on this host.
- **`apiKeys`**: array of [ManagedApiKeyInfo](../models/ManagedApiKeyInfo.md), readOnly

  Output only. Managed API keys visible to the caller without raw secrets.
- **`canManageDevices`**: `boolean`, readOnly

  Output only. Whether the caller may list and assign cluster device owners.
- **`canManageSpaceGrants`**: `boolean`, readOnly

  Output only. Whether the caller may manage sharing grants on the active
  space.
- **`canManageUsers`**: `boolean`, readOnly

  Output only. Whether the caller may list and create user accounts.
- **`devices`**: array of [ManagedDeviceInfo](../models/ManagedDeviceInfo.md), readOnly

  Output only. Assigned device ownership records visible to the caller.
- **`issuedGrants`**: array of [IssuedGrantInfo](../models/IssuedGrantInfo.md), readOnly

  Output only. Outgoing explicit resource URI rules controllable by the
  caller.
- **`ownedDevices`**: `array of string`, readOnly

  Output only. Cluster device identifiers whose job grants the caller may
  manage.
- **`permissionProviderId`**: `string`, readOnly

  Output only. Identifier of the active permission provider.
- **`spaces`**: array of [SpaceInfo](../models/SpaceInfo.md), readOnly

  Output only. Workspace data spaces accessible to the caller.
- **`supportsApiKeys`**: `boolean`, readOnly

  Output only. Whether scoped API key management is active.
- **`supportsDirectGrants`**: `boolean`, readOnly

  Output only. Whether the active permission provider accepts direct URI
  rule mutations.
- **`supportsPasswordUsers`**: `boolean`, readOnly

  Output only. Whether first-party password user creation is active.
- **`users`**: array of [ManagedUserInfo](../models/ManagedUserInfo.md), readOnly

  Output only. Registered users visible when `can_manage_users` is true.

**Example:**

```json
{
  "accessEnabled": true,
  "canManageUsers": true,
  "canManageDevices": true,
  "canManageSpaceGrants": true,
  "ownedDevices": [
    ""
  ],
  "users": [
    {}
  ],
  "devices": [
    {}
  ],
  "issuedGrants": [
    {}
  ],
  "permissionProviderId": "",
  "supportsDirectGrants": true,
  "supportsPasswordUsers": true,
  "supportsApiKeys": true,
  "spaces": [
    {}
  ],
  "apiKeys": [
    {}
  ]
}
```
