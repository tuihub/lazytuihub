# GET /api/v1/cluster:inspect

- **Method:** `GET`
- **Path:** `/api/v1/cluster:inspect`
- **Operation ID:** `ControlService_InspectCluster`
- **Tags:** ControlService

Probes configured worker peers and returns the primary coordinator's and
peers' resources and exported packet operations.

## Effective servers

- `/`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectClusterResponse](../models/InspectClusterResponse.md)

Response for InspectCluster.

- **`peers`**: array of [PeerNodeStatus](../models/PeerNodeStatus.md), readOnly

  Output only. Live probe status for each configured remote worker peer.
- **`primary`**: [PrimaryNodeInfo](../models/PrimaryNodeInfo.md), readOnly

  Output only. Resources and operations reported by the primary coordinator.
