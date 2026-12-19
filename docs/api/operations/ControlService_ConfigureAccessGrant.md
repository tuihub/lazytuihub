# POST /api/v1/access:configureAccessGrant

- **Method:** `POST`
- **Path:** `/api/v1/access:configureAccessGrant`
- **Operation ID:** `ControlService_ConfigureAccessGrant`
- **Tags:** ControlService

Grants, denies, updates, or revokes an explicit resource URI rule for a
target user or group. Set `mode` to `none` to revoke the rule.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ConfigureAccessGrantRequest](../models/ConfigureAccessGrantRequest.md)

Request for ConfigureAccessGrant.

- **`mode` (required)**: `string`

  Required. Permission mode to apply: `read`, `write`, `read-write`,
  `manage`, `all`, or `none` to revoke the rule.
- **`uri` (required)**: `string`

  Required. Canonical LazyTuiHub resource URI under a space, owned device,
  or system scope.
- **`username` (required)**: `string`

  Required. Target username or group identifier receiving or losing the rule.
- **`denied`**: `boolean`

  Optional. When true, stores an explicit deny rule instead of an allow rule.
- **`subjectKind`**: `string`

  Optional. Target subject kind: `principal` (default) or `group`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ConfigureAccessGrantResponse](../models/ConfigureAccessGrantResponse.md)

Response for ConfigureAccessGrant.

- **`canManage`**: `boolean`, readOnly

  Output only. Whether the resulting rule covers managing permissions.
- **`canRead`**: `boolean`, readOnly

  Output only. Whether the resulting rule covers reading the resource.
- **`canWrite`**: `boolean`, readOnly

  Output only. Whether the resulting rule covers writing the resource.
- **`denied`**: `boolean`, readOnly

  Output only. Whether the resulting rule is an explicit deny rule.
- **`subjectKind`**: `string`, readOnly

  Output only. Subject category: `principal` or `group`.
- **`uri`**: `string`, readOnly

  Output only. Canonical LazyTuiHub resource URI that was updated.
- **`username`**: `string`, readOnly

  Output only. Target username or group identifier whose rule was updated.
