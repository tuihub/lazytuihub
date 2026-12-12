# BootstrapWorkspaceResponse

**Type:** `object`

Response for BootstrapWorkspace.

- **`accessEnabled`**: `boolean`, readOnly

  Output only. Whether bearer access control is enabled on this host.
- **`activePluginIds`**: `array of string`, readOnly

  Output only. Identifiers of plugins that are currently active.
- **`cluster`**: [ClusterSummary](../models/ClusterSummary.md), readOnly

  Output only. Summary of the local cluster instance.
- **`pages`**: array of [WebPageSummary](../models/WebPageSummary.md), readOnly

  Output only. Ordered list of plugin pages visible to the caller.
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
  "cluster": {}
}
```
