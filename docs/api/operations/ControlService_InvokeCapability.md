# POST /api/v1/capabilities:invokeCapability

- **Method:** `POST`
- **Path:** `/api/v1/capabilities:invokeCapability`
- **Operation ID:** `ControlService_InvokeCapability`
- **Tags:** ControlService

Invokes a registered interactive capability action with JSON-encoded
arguments and separate secret values.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [InvokeCapabilityRequest](../models/InvokeCapabilityRequest.md)

Request for InvokeCapability.

- **`action` (required)**: `string`

  Required. Capability action name to invoke.
- **`group` (required)**: `string`

  Required. Capability group name containing the target action.
- **`argumentsJson`**: `object`

  Optional. Map from parameter name to its JSON-encoded argument value.

  **Additional properties:**

  `string`
- **`secrets`**: `object`

  Optional. Map from secret parameter name to its raw secret value.

  **Additional properties:**

  `string`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InvokeCapabilityResponse](../models/InvokeCapabilityResponse.md)

Response for InvokeCapability.

- **`notifications`**: `array of string`, readOnly

  Output only. Plain-text notifications emitted during execution.
- **`ok`**: `boolean`, readOnly

  Output only. Whether the capability action succeeded.
- **`outputsJson`**: `array of string`, readOnly

  Output only. Structured output items emitted during execution, each
  serialized as a UTF-8 JSON string.
- **`resultJson`**: `string`, readOnly

  Output only. Return value or failure detail serialized as a UTF-8 JSON
  string.
- **`workflowTraces`**: array of [WorkflowExecutionTrace](../models/WorkflowExecutionTrace.md), readOnly

  Output only. Workflow executions automatically captured during this
  capability call when the caller can manage system operations.
