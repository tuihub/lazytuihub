# ExecuteWorkflowRequest

**Type:** `object`

Request for ExecuteWorkflow.

- **`workflow` (required)**: `string`

  Required. Workflow resource path in the form `workflows/{workflow}`.
- **`boundaryInputs`**: array of [WorkflowBoundaryInput](../models/WorkflowBoundaryInput.md)

  Optional. Packets fed directly into the workflow's declared boundary input
  ports during this execution.

**Example:**

```json
{
  "workflow": "",
  "boundaryInputs": [
    {}
  ]
}
```
