# WorkflowNodeDescriptor

**Type:** `object`

Metadata describing a registered workflow node type and its ports.

- **`inputs`**: array of [WorkflowPortDescriptor](../models/WorkflowPortDescriptor.md), readOnly

  Output only. Declared input ports for this node type.
- **`module`**: `string`, readOnly

  Output only. Logical module grouping this node type.
- **`outputs`**: array of [WorkflowPortDescriptor](../models/WorkflowPortDescriptor.md), readOnly

  Output only. Declared output ports for this node type.
- **`ownerPlugin`**: `string`, readOnly

  Output only. Owning plugin identifier, if contributed by a plugin.
- **`requiredResource`**: `string`, readOnly

  Output only. Resource required to execute this node, if any.
- **`type`**: `string`, readOnly

  Output only. Unique node type identifier.

**Example:**

```json
{
  "type": "",
  "module": "",
  "ownerPlugin": "",
  "requiredResource": "",
  "inputs": [
    {}
  ],
  "outputs": [
    {}
  ]
}
```
