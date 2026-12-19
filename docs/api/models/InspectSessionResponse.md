# InspectSessionResponse

**Type:** `object`

Response for InspectSession.

- **`expireTime`**: `string`, format: `date-time`, readOnly

  Output only. Time at which this session expires.
- **`grants`**: array of [SessionGrant](../models/SessionGrant.md), readOnly

  Output only. Explicit resource grants for the selected space.
- **`managesSpace`**: `boolean`, readOnly

  Output only. Whether the user holds Manage access on the selected space.
- **`maxMode`**: `string`, readOnly

  Output only. Effective permission mode ceiling enforced for this
  credential, such as `all` or `read`.
- **`principalId`**: `string`, readOnly

  Output only. Stable principal identifier of the authenticated subject.
- **`space`**: `string`, readOnly

  Output only. The selected space ID. The user's default space is used
  when the X-LazyTuiHub-Space header is absent.
- **`username`**: `string`, readOnly

  Output only. The authenticated user's sign-in name.

**Example:**

```json
{
  "username": "",
  "space": "",
  "expireTime": "2000-01-01T00:00:00.000Z",
  "grants": [
    {}
  ],
  "managesSpace": true,
  "principalId": "",
  "maxMode": ""
}
```
