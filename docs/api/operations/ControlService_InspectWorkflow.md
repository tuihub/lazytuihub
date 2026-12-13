# GET /api/v1/workflows/{workflow}:inspectWorkflow

- **Method:** `GET`
- **Path:** `/api/v1/workflows/{workflow}:inspectWorkflow`
- **Operation ID:** `ControlService_InspectWorkflow`
- **Tags:** ControlService

Returns a single declared workflow along with its current execution plan
and diagnostics. Unknown workflow names return NOT_FOUND.

## Effective servers

- `/`

## Path parameters

- **`workflow` (required)**: `string`

  The workflow id.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectWorkflowResponse](../models/InspectWorkflowResponse.md)

Response for InspectWorkflow.

- **`workflow`**: [WorkflowOverview](../models/WorkflowOverview.md), readOnly

  Output only. Inspected workflow overview, plan, and diagnostics.
