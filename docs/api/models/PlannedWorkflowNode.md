# PlannedWorkflowNode

**Type:** `object`

Placement assignment for one node in a workflow execution plan.

- **`candidates`**: `array of string`, readOnly

  Output only. Ordered candidate execution instances considered for fallback.
- **`executionMode`**: `string`, readOnly

  Output only. Resolved execution mode such as `Local`, `Repeatable`, or `Owned`.
- **`id`**: `string`, readOnly

  Output only. Node identifier within the workflow.
- **`instance`**: `string`, readOnly

  Output only. Selected execution instance identifier.
- **`pluginId`**: `string`, readOnly

  Output only. Owning plugin identifier, if specified.
- **`requirements`**: `array of string`, readOnly

  Output only. Effective resource requirements for this node.
- **`type`**: `string`, readOnly

  Output only. Registered node type identifier.

**Example:**

```json
{
  "id": "",
  "type": "",
  "pluginId": "",
  "instance": "",
  "candidates": [
    ""
  ],
  "executionMode": "",
  "requirements": [
    ""
  ]
}
```
