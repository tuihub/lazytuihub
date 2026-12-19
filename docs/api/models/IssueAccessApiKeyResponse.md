# IssueAccessApiKeyResponse

**Type:** `object`

Response for IssueAccessApiKey.

- **`apiKey`**: [ManagedApiKeyInfo](../models/ManagedApiKeyInfo.md), readOnly

  Output only. Metadata summary of the issued API key.
- **`token`**: `string`, readOnly

  Output only. One-time plaintext bearer token (`lthk_...`). Present it in
  the Authorization header as a bearer credential.

**Example:**

```json
{
  "token": "",
  "apiKey": {}
}
```
