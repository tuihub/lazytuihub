# POST /api/plugins/lazytuihub.plugin.tuihub.audio/v1/works/{work}:recordAudioProgress

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/works/{work}:recordAudioProgress`
- **Operation ID:** `AudioService_RecordAudioProgress`
- **Tags:** AudioService

Records playback resume progress for one audio work and track.

## Effective servers

- `/`

## Path parameters

- **`work` (required)**: `string`

  The work id.

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [RecordAudioProgressRequest](../models/RecordAudioProgressRequest.md)

Request for RecordAudioProgress.

- **`trackId` (required)**: `string`

  Required. Track identifier currently playing.
- **`work` (required)**: `string`

  Required. Work resource name (`works/{work_id}`).
- **`completed`**: `boolean`

  Optional. Whether playback of the work has finished.
- **`position`**: `string`, pattern: `^-?(?:0|[1-9][0-9]{0,11})(?:\.[0-9]{1,9})?s$`

  Optional. Current playback position within the track.
- **`variantKey`**: `string`

  Optional. Variant key currently playing.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [RecordAudioProgressResponse](../models/RecordAudioProgressResponse.md)

Response for RecordAudioProgress.

- **`progress`**: [AudioProgressView](../models/AudioProgressView.md), readOnly

  Output only. Persisted playback resume progress.
