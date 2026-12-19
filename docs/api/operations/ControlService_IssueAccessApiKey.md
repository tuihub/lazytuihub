# POST /api/v1/access:issueAccessApiKey

- **Method:** `POST`
- **Path:** `/api/v1/access:issueAccessApiKey`
- **Operation ID:** `ControlService_IssueAccessApiKey`
- **Tags:** ControlService

Issues a scoped bearer API key for the current authenticated principal.
The plaintext secret token is returned only once in this response.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [IssueAccessApiKeyRequest](../models/IssueAccessApiKeyRequest.md)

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

## Responses

### 200 OK

**Content type:** `application/json`

schema: [IssueAccessApiKeyResponse](../models/IssueAccessApiKeyResponse.md)

Response for IssueAccessApiKey.

- **`apiKey`**: [ManagedApiKeyInfo](../models/ManagedApiKeyInfo.md), readOnly

  Output only. Metadata summary of the issued API key.
- **`token`**: `string`, readOnly

  Output only. One-time plaintext bearer token (`lthk_...`). Present it in
  the Authorization header as a bearer credential.
