# POST /api/v1/dao:cleanDaoRetention

- **Method:** `POST`
- **Path:** `/api/v1/dao:cleanDaoRetention`
- **Operation ID:** `ControlService_CleanDaoRetention`
- **Tags:** ControlService

Runs cleanup immediately across all enabled delegated retention targets and
returns their updated state.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

`object`

Request for CleanDaoRetention.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [CleanDaoRetentionResponse](../models/CleanDaoRetentionResponse.md)

Response for CleanDaoRetention.

- **`retention`**: array of [RetentionTargetView](../models/RetentionTargetView.md), readOnly

  Output only. Updated state of all registered retention targets.
