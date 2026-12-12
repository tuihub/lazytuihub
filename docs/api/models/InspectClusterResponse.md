# InspectClusterResponse

**Type:** `object`

Response for InspectCluster.

- **`peers`**: array of [PeerNodeStatus](../models/PeerNodeStatus.md), readOnly

  Output only. Live probe status for each configured remote worker peer.
- **`primary`**: [PrimaryNodeInfo](../models/PrimaryNodeInfo.md), readOnly

  Output only. Resources and operations reported by the primary coordinator.

**Example:**

```json
{
  "primary": {},
  "peers": [
    {}
  ]
}
```
