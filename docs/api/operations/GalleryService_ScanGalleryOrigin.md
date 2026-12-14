# POST /api/plugins/lazytuihub.plugin.tuihub.gallery/v1/origins:scanGalleryOrigin

- **Method:** `POST`
- **Path:** `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/origins:scanGalleryOrigin`
- **Operation ID:** `GalleryService_ScanGalleryOrigin`
- **Tags:** GalleryService

Scans or rescans a local directory using the selected gallery scanner.

## Effective servers

- `/`

## Request body

**Required:** `true`

**Content type:** `application/json`

schema: [ScanGalleryOriginRequest](../models/ScanGalleryOriginRequest.md)

Request for ScanGalleryOrigin.

- **`rootPath` (required)**: `string`

  Required. Local root directory path to scan.
- **`label`**: `string`

  Optional. Custom display label for the folder origin.
- **`scanner`**: `string`

  Optional. Scanner identifier (for example `discover`, `artbooks`, `folder`,
  or an extension scanner such as `steam-screenshots`). Defaults to `discover`.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [ScanGalleryOriginResponse](../models/ScanGalleryOriginResponse.md)

Response for ScanGalleryOrigin.

- **`itemsAffected`**: `integer`, format: `int32`, readOnly

  Output only. Number of gallery items created or updated.
- **`origin`**: [GalleryOriginInfo](../models/GalleryOriginInfo.md), readOnly

  Output only. Updated folder origin summary.
- **`scannedFiles`**: `integer`, format: `int32`, readOnly

  Output only. Number of image files scanned.
- **`unreadablePaths`**: `array of string`, readOnly

  Output only. Subdirectories that could not be read during scanning.
