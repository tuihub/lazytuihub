# GET /api/v1/workflows:inspectWorkflowCatalog

- **Method:** `GET`
- **Path:** `/api/v1/workflows:inspectWorkflowCatalog`
- **Operation ID:** `ControlService_InspectWorkflowCatalog`
- **Tags:** ControlService

Returns registered workflow node descriptors and all declared workflows
with their current execution plans and diagnostics.

## Effective servers

- `/`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectWorkflowCatalogResponse](../models/InspectWorkflowCatalogResponse.md)

Response for InspectWorkflowCatalog.

- **`nodes`**: array of [WorkflowNodeDescriptor](../models/WorkflowNodeDescriptor.md), readOnly

  Output only. Registered workflow node descriptors available on this host.
- **`workflows`**: array of [WorkflowOverview](../models/WorkflowOverview.md), readOnly

  Output only. Declared workflows with their current plans and diagnostics.
