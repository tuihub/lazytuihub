# DeclaredNodeSummary

**Type:** `object`

Workflow node summary persisted in a plugin declaration.

- **`inputs`**: array of [WorkflowPortDescriptor](../models/WorkflowPortDescriptor.md), readOnly

  Output only. Declared input ports.
- **`module`**: `string`, readOnly

  Output only. Logical module name.
- **`outputs`**: array of [WorkflowPortDescriptor](../models/WorkflowPortDescriptor.md), readOnly

  Output only. Declared output ports.
- **`requiredResource`**: `string`, readOnly

  Output only. Resource name required by this node, if any.
- **`type`**: `string`, readOnly

  Output only. Node type identifier.

**Example:**

```json
{
  "type": "",
  "module": "",
  "inputs": [
    {}
  ],
  "outputs": [
    {}
  ],
  "requiredResource": ""
}
```
