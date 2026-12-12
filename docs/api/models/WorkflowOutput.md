# WorkflowOutput

**Type:** `object`

A single output packet emitted by a workflow execution.

- **`payloadJson`**: `string`, readOnly

  Output only. Packet payload serialized as a UTF-8 JSON string.
- **`reference`**: [WorkflowDataReference](../models/WorkflowDataReference.md), readOnly

  Output only. Data reference attached to the packet, if present.

**Example:**

```json
{
  "reference": {},
  "payloadJson": ""
}
```
