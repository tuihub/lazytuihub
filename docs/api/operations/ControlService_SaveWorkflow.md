# POST /api/v1/workflows:saveWorkflow

- **Method:** `POST`
- **Path:** `/api/v1/workflows:saveWorkflow`
- **Operation ID:** `ControlService_SaveWorkflow`
- **Tags:** ControlService

Creates or replaces a workflow definition and returns its updated overview,
execution plan, and diagnostics.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [SaveWorkflowRequest](../models/SaveWorkflowRequest.md)

Request for SaveWorkflow.

- **`definition` (required)**: [WorkflowDefinition](../models/WorkflowDefinition.md)

  Required. Complete workflow graph definition to create or replace.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [SaveWorkflowResponse](../models/SaveWorkflowResponse.md)

Response for SaveWorkflow.

- **`workflow`**: [WorkflowOverview](../models/WorkflowOverview.md), readOnly

  Output only. Saved workflow overview, plan, and diagnostics.
