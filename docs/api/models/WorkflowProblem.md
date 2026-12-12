# WorkflowProblem

**Type:** `object`

A diagnostic explaining why a workflow or node cannot currently execute.

- **`nodeId`**: `string`, readOnly

  Output only. Node identifier associated with the problem, if node-scoped.
- **`nodeType`**: `string`, readOnly

  Output only. Node type associated with the problem, if known.
- **`pluginId`**: `string`, readOnly

  Output only. Owning plugin identifier associated with the problem, if any.
- **`reason`**: `string`, readOnly

  Output only. Human-readable diagnostic describing the problem.

**Example:**

```json
{
  "nodeId": "",
  "nodeType": "",
  "pluginId": "",
  "reason": ""
}
```
