# POST /api/v1/access:addAccessUser

- **Method:** `POST`
- **Path:** `/api/v1/access:addAccessUser`
- **Operation ID:** `ControlService_AddAccessUser`
- **Tags:** ControlService

Creates a new user with a personal default space when access control is
enabled.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [AddAccessUserRequest](../models/AddAccessUserRequest.md)

Request for AddAccessUser.

- **`password` (required)**: `string`

  Required. Initial password for the new user.
- **`username` (required)**: `string`

  Required. Unique login username for the new user.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [AddAccessUserResponse](../models/AddAccessUserResponse.md)

Response for AddAccessUser.

- **`user`**: [ManagedUserInfo](../models/ManagedUserInfo.md), readOnly

  Output only. Created user summary.
