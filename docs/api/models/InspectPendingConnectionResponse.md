# InspectPendingConnectionResponse

**Type:** `object`

Response for InspectPendingConnection.

- **`error`**: `string`, readOnly

  Output only. Failure diagnostic when `status` is `failed`.
- **`origin`**: [GameOriginInfo](../models/GameOriginInfo.md), readOnly

  Output only. Connected origin details when `status` is `connected`.
- **`status`**: `string`, readOnly

  Output only. Current flow state: `pending`, `connected`, or `failed`.

**Example:**

```json
{
  "status": "",
  "origin": {},
  "error": ""
}
```
