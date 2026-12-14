# POST /api/plugins/lazytuihub.plugin.tuihub.audio/v1/works/{work}:fillAudioWork

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/works/{work}:fillAudioWork`
- **Operation ID:** `AudioService_FillAudioWork`
- **Tags:** AudioService

Automatically links unambiguous catalog matches from observation anchors
and release catalog numbers.

## Effective servers

- `/`

## Path parameters

- **`work` (required)**: `string`

  The work id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [FillAudioWorkRequest](../models/FillAudioWorkRequest.md)

Request for FillAudioWork.

- **`work` (required)**: `string`

  Required. Work resource name (`works/{work_id}`).

## Responses

### 200 OK

**Content type:** `application/json`

schema: [FillAudioWorkResponse](../models/FillAudioWorkResponse.md)

Response for FillAudioWork.

- **`detail`**: [AudioWorkDetail](../models/AudioWorkDetail.md), readOnly

  Output only. Updated audio work details after auto-matching.
- **`linkedCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of newly linked catalog providers.
