# POST /api/v1/access:configureAccessGrant

- **Method:** `POST`
- **Path:** `/api/v1/access:configureAccessGrant`
- **Operation ID:** `ControlService_ConfigureAccessGrant`
- **Tags:** ControlService

Grants, updates, or revokes an explicit resource URI permission for a
target username. Set `mode` to `none` to revoke the grant.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ConfigureAccessGrantRequest](../models/ConfigureAccessGrantRequest.md)

Request for ConfigureAccessGrant.

- **`mode` (required)**: `string`

  Required. Permission mode to apply: `read`, `write`, `read-write`, or
  `none` to revoke the grant.
- **`uri` (required)**: `string`

  Required. Canonical LazyTuiHub resource URI under an account or owned
  device jobs scope.
- **`username` (required)**: `string`

  Required. Login username receiving or losing the grant.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ConfigureAccessGrantResponse](../models/ConfigureAccessGrantResponse.md)

Response for ConfigureAccessGrant.

- **`canRead`**: `boolean`, readOnly

  Output only. Whether the resulting grant allows reading the resource.
- **`canWrite`**: `boolean`, readOnly

  Output only. Whether the resulting grant allows writing the resource.
- **`uri`**: `string`, readOnly

  Output only. Canonical LazyTuiHub resource URI that was updated.
- **`username`**: `string`, readOnly

  Output only. Login username whose grant was updated.
