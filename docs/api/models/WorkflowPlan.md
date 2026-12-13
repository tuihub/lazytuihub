# WorkflowPlan

**Type:** `object`

Resolved placement and routing plan for an executable workflow.

- **`bufferCapacity`**: `integer`, format: `int32`, readOnly

  Output only. Channel buffer capacity used by the planned run.
- **`connections`**: array of [WorkflowConnection](../models/WorkflowConnection.md), readOnly

  Output only. Planned edges between nodes.
- **`inputs`**: array of [WorkflowBoundaryPort](../models/WorkflowBoundaryPort.md), readOnly

  Output only. Boundary input ports exposed by the planned workflow.
- **`nodes`**: array of [PlannedWorkflowNode](../models/PlannedWorkflowNode.md), readOnly

  Output only. Placement details for every node in the plan.
- **`outputs`**: array of [WorkflowBoundaryPort](../models/WorkflowBoundaryPort.md), readOnly

  Output only. Boundary output ports exposed by the planned workflow.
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
  },
  "inputs": [
    {}
  ],
  "outputs": [
    {}
  ]
}
```
