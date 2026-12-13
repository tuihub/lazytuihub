# WorkflowBoundaryInput

**Type:** `object`

Packet payloads supplied for one declared boundary input port of a workflow.

- **`node` (required)**: `string`

  Required. Node identifier owning the boundary input port.
- **`payloadsJson` (required)**: `array of string`

  Required. Ordered packet payloads serialized as UTF-8 JSON literals
  matching the target port's CLR data type.
- **`port` (required)**: `string`

  Required. Input port name on the target node.

**Example:**

```json
{
  "node": "",
  "port": "",
  "payloadsJson": [
    ""
  ]
}
```
