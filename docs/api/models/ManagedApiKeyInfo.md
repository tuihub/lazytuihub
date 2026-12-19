# ManagedApiKeyInfo

**Type:** `object`

Summary of one managed API key without exposing the secret bearer token.

- **`createTime`**: `string`, format: `date-time`, readOnly

  Output only. Creation timestamp of this API key.
- **`displayName`**: `string`, readOnly

  Output only. Human-readable label assigned to the API key.
- **`expireTime`**: `string`, format: `date-time`, readOnly

  Output only. Optional expiration timestamp of this API key.
- **`keyId`**: `string`, readOnly

  Output only. Unique API key identifier used when revoking the key.
- **`maxMode`**: `string`, readOnly

  Output only. Maximum permission mode enforced when this key authenticates.
- **`principal`**: `string`, readOnly

  Output only. Principal username that owns the API key.
- **`scopedSpace`**: `string`, readOnly

  Output only. Optional workspace space identifier pinned to this key.

**Example:**

```json
{
  "keyId": "",
  "displayName": "",
  "principal": "",
  "maxMode": "",
  "scopedSpace": "",
  "expireTime": "2000-01-01T00:00:00.000Z",
  "createTime": "2000-01-01T00:00:00.000Z"
}
```
