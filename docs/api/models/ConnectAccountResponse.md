# ConnectAccountResponse

**Type:** `object`

Response for ConnectAccount.

- **`authorizationUri`**: `string`, readOnly

  Output only. Interactive browser authorization URI when `status` is
  `pending`.
- **`origin`**: [GameOriginInfo](../models/GameOriginInfo.md), readOnly

  Output only. Connected origin details when `status` is `connected`.
- **`pendingId`**: `string`, readOnly

  Output only. Pending flow identifier to poll when `status` is `pending`.
- **`status`**: `string`, readOnly

  Output only. Connection flow outcome, either `connected` or `pending`.

**Example:**

```json
{
  "status": "",
  "origin": {},
  "pendingId": "",
  "authorizationUri": ""
}
```
