# GET /api/v1/dao:inspect

- **Method:** `GET`
- **Path:** `/api/v1/dao:inspect`
- **Operation ID:** `ControlService_InspectDao`
- **Tags:** ControlService

Returns published DAO providers, per-plugin DAO requirements and offers,
and delegated retention targets.

## Effective servers

- `/`

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectDaoResponse](../models/InspectDaoResponse.md)

Response for InspectDao.

- **`cleanupNotice`**: `string`, readOnly

  Output only. Notice describing the scope of shared retention cleanup.
- **`migrations`**: array of [SchemaMigrationTrackInfo](../models/SchemaMigrationTrackInfo.md), readOnly

  Output only. Applied schema migration tracks in the workspace database.
- **`retention`**: array of [RetentionTargetView](../models/RetentionTargetView.md), readOnly

  Output only. Registered retention targets managed by the retention runtime.
