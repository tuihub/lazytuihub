# WorkflowConnection

**Type:** `object`

A directed connection from one node's output port to another's input port.

- **`source` (required)**: `string`

  Required. Identifier of the source node.
- **`sourcePort` (required)**: `string`

  Required. Output port name on the source node.
- **`target` (required)**: `string`

  Required. Identifier of the target node.
- **`targetPort` (required)**: `string`

  Required. Input port name on the target node.

**Example:**

```json
{
  "source": "",
  "sourcePort": "",
  "target": "",
  "targetPort": ""
}
```
