# WorkflowConnection

**Type:** `object`

A directed connection from one node's output port to another's input port.

- **`source`**: `string`, readOnly

  Output only. Identifier of the source node.
- **`sourcePort`**: `string`, readOnly

  Output only. Output port name on the source node.
- **`target`**: `string`, readOnly

  Output only. Identifier of the target node.
- **`targetPort`**: `string`, readOnly

  Output only. Input port name on the target node.

**Example:**

```json
{
  "source": "",
  "sourcePort": "",
  "target": "",
  "targetPort": ""
}
```
