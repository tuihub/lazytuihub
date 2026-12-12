# WorkflowNode

**Type:** `object`

A single configured node instance inside a workflow graph.

- **`id` (required)**: `string`

  Required. Node identifier unique within the workflow definition.
- **`type` (required)**: `string`

  Required. Registered node type identifier.
- **`pluginId`**: `string`

  Optional. Owning plugin identifier retained for diagnostics when missing.
- **`requiredResources`**: `array of string`

  Optional. Additional resource names required to schedule this node.
- **`settingsJson`**: `string`

  Optional. Node settings encoded as a UTF-8 JSON object string.

**Example:**

```json
{
  "id": "",
  "type": "",
  "pluginId": "",
  "requiredResources": [
    ""
  ],
  "settingsJson": ""
}
```
