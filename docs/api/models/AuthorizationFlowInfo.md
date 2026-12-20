# AuthorizationFlowInfo

**Type:** `object`

Summary of an in-flight or historical authorization flow managed by the
active permission provider.

- **`createTime`**: `string`, format: `date-time`, readOnly

  Output only. Time when this flow was initiated.
- **`denied`**: `boolean`, readOnly

  Output only. Whether the flow targets an explicit deny rule.
- **`externalUri`**: `string`, readOnly

  Output only. Optional external approval URI provided by third-party
  permission providers.
- **`flowId`**: `string`, readOnly

  Output only. Stable authorization flow identifier.
- **`mode`**: `string`, readOnly

  Output only. Requested permission mode (`read`, `write`, `read-write`,
  `manage`, or `all`).
- **`reason`**: `string`, readOnly

  Output only. Optional human-readable rationale provided by the requester.
- **`requesterDisplayName`**: `string`, readOnly

  Output only. Display name of the requester.
- **`requesterPrincipalId`**: `string`, readOnly

  Output only. Principal identifier that initiated this flow.
- **`resolutionNote`**: `string`, readOnly

  Output only. Optional decision note recorded when resolved.
- **`resolver`**: `string`, readOnly

  Output only. Actor or provider identifier that resolved this flow.
- **`resolveTime`**: `string`, format: `date-time`, readOnly

  Output only. Time when this flow reached a terminal status, if resolved.
- **`resourceUri`**: `string`, readOnly

  Output only. Canonical LazyTuiHub resource URI targeted by this flow.
- **`status`**: `string`, readOnly

  Output only. Current flow status: `pending`, `approved`, `denied`,
  `cancelled`, or `expired`.
- **`subjectKind`**: `string`, readOnly

  Output only. Target subject category: `principal` or `group`.
- **`targetSubject`**: `string`, readOnly

  Output only. Target user or group identifier receiving the rule.
- **`updateTime`**: `string`, format: `date-time`, readOnly

  Output only. Time when this flow was last updated.

**Example:**

```json
{
  "flowId": "",
  "status": "",
  "resourceUri": "",
  "mode": "",
  "denied": true,
  "requesterPrincipalId": "",
  "requesterDisplayName": "",
  "targetSubject": "",
  "subjectKind": "",
  "reason": "",
  "resolutionNote": "",
  "externalUri": "",
  "createTime": "2000-01-01T00:00:00.000Z",
  "updateTime": "2000-01-01T00:00:00.000Z",
  "resolveTime": "2000-01-01T00:00:00.000Z",
  "resolver": ""
}
```
