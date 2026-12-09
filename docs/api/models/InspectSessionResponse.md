# InspectSessionResponse

**Type:** `object`

Response for InspectSession.

- **`account`**: `string`, readOnly

  Output only. The selected account ID. The user's personal account is used
  when the X-LazyTuiHub-Account header is absent.
- **`expireTime`**: `string`, format: `date-time`, readOnly

  Output only. Time at which this session expires.
- **`grants`**: array of [SessionGrant](../models/SessionGrant.md), readOnly

  Output only. Explicit resource grants for the selected account.
- **`ownsAccount`**: `boolean`, readOnly

  Output only. Whether the user owns the selected account. An account owner
  also has read-write access to that account's plugin data.
- **`username`**: `string`, readOnly

  Output only. The authenticated user's sign-in name.

**Example:**

```json
{
  "username": "",
  "account": "",
  "expireTime": "2000-01-01T00:00:00.000Z",
  "grants": [
    {}
  ],
  "ownsAccount": true
}
```
