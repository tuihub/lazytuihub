# POST /api/plugins/lazytuihub.plugin.tuihub.games/v1/installations:scan

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.games/v1/installations:scan`
- **Operation ID:** `GamesService_ScanInstallations`
- **Tags:** GamesService

Scans a local directory using the selected installation scanner and updates
local availability records.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ScanInstallationsRequest](../models/ScanInstallationsRequest.md)

Request for ScanInstallations.

- **`root` (required)**: `string`

  Required. Root directory path to scan on the host filesystem.
- **`scanner` (required)**: `string`

  Required. Local installation scanner identifier.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ScanInstallationsResponse](../models/ScanInstallationsResponse.md)

Response for ScanInstallations.

- **`foundCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of local installations discovered during the scan.
- **`unreadable`**: `array of string`, readOnly

  Output only. Subdirectory paths that could not be read during the scan.
