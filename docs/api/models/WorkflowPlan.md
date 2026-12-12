# WorkflowPlan

**Type:** `object`

Resolved placement and routing plan for an executable workflow.

- **`bufferCapacity`**: `integer`, format: `int32`, readOnly

  Output only. Channel buffer capacity used by the planned run.
- **`connections`**: array of [WorkflowConnection](../models/WorkflowConnection.md), readOnly

  Output only. Planned edges between nodes.
- **`nodes`**: array of [PlannedWorkflowNode](../models/PlannedWorkflowNode.md), readOnly

  Output only. Placement details for every node in the plan.
- **`unavailablePeers`**: `object`, readOnly

  Output only. Map from unreachable peer endpoint to its diagnostic error.

  **Additional properties:**

  `string`

**Example:**

```json
{
  "bufferCapacity": 1,
  "nodes": [
    {}
  ],
  "connections": [
    {}
  ],
  "unavailablePeers": {
    "additionalProperty": ""
  }
}
```
