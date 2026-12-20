# ResolveAuthorizationFlowRequest

**Type:** `object`

Request for ResolveAuthorizationFlow.

- **`action` (required)**: `string`

  Required. Resolution action: `approve`, `deny`, or `cancel`.
- **`flowId` (required)**: `string`

  Required. Identifier of the pending authorization flow to resolve.
- **`note`**: `string`

  Optional. Human-readable note explaining the decision.

**Example:**

```json
{
  "flowId": "",
  "action": "",
  "note": ""
}
```
