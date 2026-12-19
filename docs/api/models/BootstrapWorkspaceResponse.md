# BootstrapWorkspaceResponse

**Type:** `object`

Response for BootstrapWorkspace.

- **`accessEnabled`**: `boolean`, readOnly

  Output only. Whether bearer access control is enabled on this host.
- **`accessibleSpaces`**: array of [SpaceInfo](../models/SpaceInfo.md), readOnly

  Output only. Workspace data spaces accessible to the current caller.
- **`activePluginIds`**: `array of string`, readOnly

  Output only. Identifiers of plugins that are currently active.
- **`authDescriptor`**: [ClientAuthDescriptorInfo](../models/ClientAuthDescriptorInfo.md), readOnly

  Output only. Client authentication descriptor for the active auth provider.
- **`cluster`**: [ClusterSummary](../models/ClusterSummary.md), readOnly

  Output only. Summary of the local cluster instance.
- **`pages`**: array of [WebPageSummary](../models/WebPageSummary.md), readOnly

  Output only. Ordered list of plugin pages visible to the caller.
- **`permissionProviderId`**: `string`, readOnly

  Output only. Active permission provider identifier on this host.
- **`resourceLinks`**: array of [WebResourceLinkSummary](../models/WebResourceLinkSummary.md), readOnly

  Output only. Active plugin resource deep-link routing rules.
- **`session`**: [WorkspaceSession](../models/WorkspaceSession.md), readOnly

  Output only. Summary of the active user or local workstation session.

**Example:**

```json
{
  "accessEnabled": true,
  "session": {},
  "activePluginIds": [
    ""
  ],
  "pages": [
    {}
  ],
  "cluster": {},
  "accessibleSpaces": [
    {}
  ],
  "authDescriptor": {},
  "permissionProviderId": "",
  "resourceLinks": [
    {}
  ]
}
```
