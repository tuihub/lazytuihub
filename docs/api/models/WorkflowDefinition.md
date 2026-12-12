# WorkflowDefinition

**Type:** `object`

Graph definition of a workflow pipeline.

- **`workflow` (required)**: `string`

  Required. Unique workflow identifier.
- **`bufferCapacity`**: `integer`, format: `int32`

  Optional. Bounded channel buffer capacity between connected nodes.
- **`connections`**: array of [WorkflowConnection](../models/WorkflowConnection.md)

  Optional. Directed connections between node output and input ports.
- **`nodes`**: array of [WorkflowNode](../models/WorkflowNode.md)

  Optional. Nodes included in this workflow graph.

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
  "bufferCapacity": 1
}
```
