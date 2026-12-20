# InitiateAuthorizationFlowRequest

**Type:** `object`

Request for InitiateAuthorizationFlow.

- **`mode` (required)**: `string`

  Required. Requested permission mode (`read`, `write`, `read-write`,
  `manage`, or `all`).
- **`resourceUri` (required)**: `string`

  Required. Canonical LazyTuiHub resource URI to request or delegate access
  for.
- **`denied`**: `boolean`

  Optional. When true, requests an explicit deny rule instead of allow.
- **`metadata`**: `object`

  Optional. Provider-specific key-value context passed to the active
  permission provider.

  **Additional properties:**

  `string`
- **`reason`**: `string`

  Optional. Human-readable justification shown to approvers.
- **`subjectKind`**: `string`

  Optional. Target subject category: `principal` (default) or `group`.
- **`targetSubject`**: `string`

  Optional. Target user or group identifier. Omit to request access for the
  current caller.

**Example:**

```json
{
  "resourceUri": "",
  "mode": "",
  "targetSubject": "",
  "subjectKind": "",
  "denied": true,
  "reason": "",
  "metadata": {
    "additionalProperty": ""
  }
}
```
