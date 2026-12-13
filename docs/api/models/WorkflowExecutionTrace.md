# WorkflowExecutionTrace

**Type:** `object`

Recorded topology, placement plan, outputs, and node progress for one
workflow run triggered during an interactive capability call.

- **`outputs`**: array of [WorkflowOutput](../models/WorkflowOutput.md), readOnly

  Output only. Terminal output packets emitted during this workflow run.
- **`overview`**: [WorkflowOverview](../models/WorkflowOverview.md), readOnly

  Output only. Resolved workflow definition, diagnostics, and placement plan
  used for this execution.
- **`progress`**: array of [WorkflowNodeProgress](../models/WorkflowNodeProgress.md), readOnly

  Output only. Node lifecycle progress events recorded during this run.
- **`workflow`**: `string`, readOnly

  Output only. Identifier of the executed workflow.

**Example:**

```json
{
  "workflow": "",
  "overview": {},
  "outputs": [
    {}
  ],
  "progress": [
    {}
  ]
}
```
