# WorkflowNode

**Type:** `object`

A single configured node instance inside a workflow graph.

- **`id`**: `string`, readOnly

  Output only. Node identifier unique within the workflow definition.
- **`pluginId`**: `string`, readOnly

  Output only. Owning plugin identifier retained for diagnostics when missing.
- **`requiredResources`**: `array of string`, readOnly

  Output only. Additional resource names required to schedule this node.
- **`settingsJson`**: `string`, readOnly

  Output only. Node settings encoded as a UTF-8 JSON object string.
- **`type`**: `string`, readOnly

  Output only. Registered node type identifier.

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
