# IssueAccessApiKeyRequest

**Type:** `object`

Request for IssueAccessApiKey.

- **`displayName` (required)**: `string`

  Required. Human-readable label for the new API key.
- **`maxMode` (required)**: `string`

  Required. Maximum permission mode ceiling: `read`, `write`, `read-write`,
  `manage`, or `all`.
- **`expireTime`**: `string`, format: `date-time`

  Optional. Expiration time for the issued key. Omit for no expiration.
- **`scopedSpace`**: `string`

  Optional. Workspace space identifier to pin this key to.

**Example:**

```json
{
  "displayName": "",
  "maxMode": "",
  "scopedSpace": "",
  "expireTime": "2000-01-01T00:00:00.000Z"
}
```
