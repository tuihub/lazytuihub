# POST /api/plugins/lazytuihub.plugin.tuihub.audio/v1/origins:scanAudioOrigin

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.audio/v1/origins:scanAudioOrigin`
- **Operation ID:** `AudioService_ScanAudioOrigin`
- **Tags:** AudioService

Scans or rescans a local directory for audio works, discs, nested variants,
CUE sheets, covers, and companion scripts or booklets.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ScanAudioOriginRequest](../models/ScanAudioOriginRequest.md)

Request for ScanAudioOrigin.

- **`rootPath` (required)**: `string`

  Required. Local root directory path to scan.
- **`label`**: `string`

  Optional. Human-readable label for the folder origin.
- **`scanner`**: `string`

  Optional. Scanner identifier (`discover`, `folders`, or an extension
  scanner). Defaults to `discover`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ScanAudioOriginResponse](../models/ScanAudioOriginResponse.md)

Response for ScanAudioOrigin.

- **`origin`**: [AudioOriginInfo](../models/AudioOriginInfo.md), readOnly

  Output only. Updated folder origin summary.
- **`tracksIndexed`**: `integer`, format: `int32`, readOnly

  Output only. Number of audio tracks indexed (including virtual CUE tracks).
- **`unreadablePaths`**: `array of string`, readOnly

  Output only. Subdirectories that could not be read during scanning.
- **`worksAffected`**: `integer`, format: `int32`, readOnly

  Output only. Number of audio works created or updated.
