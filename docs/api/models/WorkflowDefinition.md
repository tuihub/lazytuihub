# WorkflowDefinition

**Type:** `object`

Graph definition of a declared workflow pipeline.

- **`bufferCapacity`**: `integer`, format: `int32`, readOnly

  Output only. Bounded channel buffer capacity between connected nodes.
- **`connections`**: array of [WorkflowConnection](../models/WorkflowConnection.md), readOnly

  Output only. Directed connections between node output and input ports.
- **`inputs`**: array of [WorkflowBoundaryPort](../models/WorkflowBoundaryPort.md), readOnly

  Output only. Workflow boundary input ports fed directly by callers.
- **`nodes`**: array of [WorkflowNode](../models/WorkflowNode.md), readOnly

  Output only. Nodes included in this workflow graph.
- **`outputs`**: array of [WorkflowBoundaryPort](../models/WorkflowBoundaryPort.md), readOnly

  Output only. Workflow boundary output ports collected by callers.
- **`workflow`**: `string`, readOnly

  Output only. Unique workflow identifier.

**Example:**

```json
{
  "workflow": "",
  "nodes": [
    {}
  ],
  "connections": [
    {}
  ],
  "bufferCapacity": 1,
  "inputs": [
    {}
  ],
  "outputs": [
    {}
  ]
}
```
