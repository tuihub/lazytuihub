# POST /api/v1/access:revokeAccessApiKey

- **Method:** `POST`
- **Path:** `/api/v1/access:revokeAccessApiKey`
- **Operation ID:** `ControlService_RevokeAccessApiKey`
- **Tags:** ControlService

Revokes a previously issued bearer API key by its key identifier.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [RevokeAccessApiKeyRequest](../models/RevokeAccessApiKeyRequest.md)

Request for RevokeAccessApiKey.

- **`keyId` (required)**: `string`

  Required. Identifier of the API key to revoke.

## Responses

### 200 OK

**Content type:** `application/json`

`object`

Response for RevokeAccessApiKey.
