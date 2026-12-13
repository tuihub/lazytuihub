# WorkflowOverview

**Type:** `object`

Overview of a declared workflow, its validation problems, and execution plan.

- **`definition`**: [WorkflowDefinition](../models/WorkflowDefinition.md), readOnly

  Output only. Declared workflow graph definition.
- **`executable`**: `boolean`, readOnly

  Output only. Whether the workflow currently has an executable plan.
- **`plan`**: [WorkflowPlan](../models/WorkflowPlan.md), readOnly

  Output only. Resolved execution plan when the workflow is executable.
- **`problems`**: array of [WorkflowProblem](../models/WorkflowProblem.md), readOnly

  Output only. Validation or placement problems preventing execution.
- **`workflow`**: `string`, readOnly

  Output only. Unique workflow identifier.

**Example:**

```json
{
  "workflow": "",
  "definition": {},
  "executable": true,
  "problems": [
    {}
  ],
  "plan": {}
}
```
