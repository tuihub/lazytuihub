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

- **`collection` (required)**: `string`

  Required. Logical KV collection name within the owner scope.
- **`owner` (required)**: `string`

  Required. Plugin identifier owning the registered retention target.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ResumeDaoRetentionResponse](../models/ResumeDaoRetentionResponse.md)

Response for ResumeDaoRetention.

- **`retention`**: array of [RetentionTargetView](../models/RetentionTargetView.md), readOnly

  Output only. Updated state of all registered retention targets.
