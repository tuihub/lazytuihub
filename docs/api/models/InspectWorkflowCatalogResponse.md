# InspectWorkflowCatalogResponse

**Type:** `object`

Response for InspectWorkflowCatalog.

- **`nodes`**: array of [WorkflowNodeDescriptor](../models/WorkflowNodeDescriptor.md), readOnly

  Output only. Registered workflow node descriptors available on this host.
- **`workflows`**: array of [WorkflowOverview](../models/WorkflowOverview.md), readOnly

  Output only. Declared workflows with their current plans and diagnostics.

**Example:**

```json
{
  "nodes": [
    {}
  ],
  "workflows": [
    {}
  ]
}
```
