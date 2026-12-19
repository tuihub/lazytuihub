# InspectWorkspaceStatusResponse

**Type:** `object`

Response for InspectWorkspaceStatus.

- **`accessEnabled`**: `boolean`, readOnly

  Output only. Whether bearer access control is enabled on this host.
- **`authDescriptor`**: [ClientAuthDescriptorInfo](../models/ClientAuthDescriptorInfo.md), readOnly

  Output only. Client authentication descriptor for the active auth provider.
- **`clusterId`**: `string`, readOnly

  Output only. The configured cluster identity of this host instance.
- **`permissionProviderId`**: `string`, readOnly

  Output only. Active permission provider identifier on this host.

**Example:**

```json
{
  "accessEnabled": true,
  "clusterId": "",
  "authDescriptor": {},
  "permissionProviderId": ""
}
```
