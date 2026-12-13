# POST /api/v1/workflows/{workflow}:executeWorkflow

- **Method:** `POST`
- **Path:** `/api/v1/workflows/{workflow}:executeWorkflow`
- **Operation ID:** `ControlService_ExecuteWorkflow`
- **Tags:** ControlService

Runs a declared workflow once to completion and returns emitted output
packets and node execution progress items.

## Effective servers

- `/`

## Path parameters

- **`workflow` (required)**: `string`

  The workflow id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ExecuteWorkflowRequest](../models/ExecuteWorkflowRequest.md)

Request for ExecuteWorkflow.

- **`workflow` (required)**: `string`

  Required. Workflow resource path in the form `workflows/{workflow}`.
- **`boundaryInputs`**: array of [WorkflowBoundaryInput](../models/WorkflowBoundaryInput.md)

  Optional. Packets fed directly into the workflow's declared boundary input
  ports during this execution.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ExecuteWorkflowResponse](../models/ExecuteWorkflowResponse.md)

Response for ExecuteWorkflow.

- **`outputs`**: array of [WorkflowOutput](../models/WorkflowOutput.md), readOnly

  Output only. Terminal output packets emitted during execution.
- **`progress`**: array of [WorkflowNodeProgress](../models/WorkflowNodeProgress.md), readOnly

  Output only. Progress events recorded for nodes during execution.
- **`workflow`**: `string`, readOnly

  Output only. Identifier of the executed workflow.
