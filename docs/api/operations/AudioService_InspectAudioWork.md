# GET /api/plugins/lazytuihub.plugin.tuihub.audio/v1/works/{work}:inspectAudioWork

- **Method:** `GET`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/works/{work}:inspectAudioWork`
- **Operation ID:** `AudioService_InspectAudioWork`
- **Tags:** AudioService

Returns complete details for one audio work including variants, tracks,
companion attachments, catalog links, observations, overrides, and progress.

## Effective servers

- `/`

## Path parameters

- **`work` (required)**: `string`

  The work id.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [InspectAudioWorkResponse](../models/InspectAudioWorkResponse.md)

Response for InspectAudioWork.

- **`detail`**: [AudioWorkDetail](../models/AudioWorkDetail.md), readOnly

  Output only. Complete work details including variants, tracks, scripts, and observations.
