# ExecuteWorkflowResponse

**Type:** `object`

Response for ExecuteWorkflow.

- **`outputs`**: array of [WorkflowOutput](../models/WorkflowOutput.md), readOnly

  Output only. Terminal output packets emitted during execution.
- **`progress`**: array of [WorkflowNodeProgress](../models/WorkflowNodeProgress.md), readOnly

  Output only. Progress events recorded for nodes during execution.
- **`workflow`**: `string`, readOnly

  Output only. Identifier of the executed workflow.

**Example:**

```json
{
  "workflow": "",
  "outputs": [
    {}
  ],
  "progress": [
    {}
  ]
}
```
