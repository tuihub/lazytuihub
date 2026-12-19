# POST /api/v1/sessions:authenticateUser

- **Method:** `POST`
- **Path:** `/api/v1/sessions:authenticateUser`
- **Operation ID:** `SessionService_AuthenticateUser`
- **Tags:** SessionService

Exchanges a username and password for a revocable user session.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [AuthenticateUserRequest](../models/AuthenticateUserRequest.md)

Request for AuthenticateUser.

- **`password` (required)**: `string`

  Required. The user's password.
- **`username` (required)**: `string`

  Required. The user's configured sign-in name.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [AuthenticateUserResponse](../models/AuthenticateUserResponse.md)

Response for AuthenticateUser.

- **`expireTime`**: `string`, format: `date-time`, readOnly

  Output only. Time at which the credential expires.
- **`space`**: `string`, readOnly

  Output only. The user's default space ID. Business calls default to this
  space. Use the X-LazyTuiHub-Space header to select another space
  accessible to the user.
- **`token`**: `string`, readOnly

  Output only. Present this credential in the Authorization header as a
  bearer token. RevokeSession invalidates the token before it would expire.
