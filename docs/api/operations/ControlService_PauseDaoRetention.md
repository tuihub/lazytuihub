# POST /api/v1/dao:pauseDaoRetention

- **Method:** `POST`
- **Path:** `/api/v1/dao:pauseDaoRetention`
- **Operation ID:** `ControlService_PauseDaoRetention`
- **Tags:** ControlService

Pauses automatic retention cleanup for one explicitly delegated plugin
table and returns the updated retention list.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [PauseDaoRetentionRequest](../models/PauseDaoRetentionRequest.md)

Request for PauseDaoRetention.

- **`owner` (required)**: `string`

  Required. Plugin identifier owning the delegated retention target.
- **`table` (required)**: `string`

  Required. Table name within the owner namespace.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [PauseDaoRetentionResponse](../models/PauseDaoRetentionResponse.md)

Response for PauseDaoRetention.

- **`retention`**: array of [RetentionTargetView](../models/RetentionTargetView.md), readOnly

  Output only. Updated state of all delegated retention targets.
