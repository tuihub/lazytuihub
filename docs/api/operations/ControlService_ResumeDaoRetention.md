# POST /api/v1/dao:resumeDaoRetention

- **Method:** `POST`
- **Path:** `/api/v1/dao:resumeDaoRetention`
- **Operation ID:** `ControlService_ResumeDaoRetention`
- **Tags:** ControlService

Resumes automatic retention cleanup for one explicitly delegated plugin
table and returns the updated retention list.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ResumeDaoRetentionRequest](../models/ResumeDaoRetentionRequest.md)

Request for ResumeDaoRetention.

- **`owner` (required)**: `string`

  Required. Plugin identifier owning the delegated retention target.
- **`table` (required)**: `string`

  Required. Table name within the owner namespace.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ResumeDaoRetentionResponse](../models/ResumeDaoRetentionResponse.md)

Response for ResumeDaoRetention.

- **`retention`**: array of [RetentionTargetView](../models/RetentionTargetView.md), readOnly

  Output only. Updated state of all delegated retention targets.
