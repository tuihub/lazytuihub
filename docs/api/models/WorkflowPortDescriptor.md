# WorkflowPortDescriptor

**Type:** `object`

Metadata describing a single input or output port on a workflow node.

- **`dataType`**: `string`, readOnly

  Output only. CLR or logical data type carried by the port.
- **`delivery`**: `string`, readOnly

  Output only. Delivery semantics for the port such as `Stream` or `Single`.
- **`port`**: `string`, readOnly

  Output only. Port name within the node.

**Example:**

```json
{
  "port": "",
  "dataType": "",
  "delivery": ""
}
```
