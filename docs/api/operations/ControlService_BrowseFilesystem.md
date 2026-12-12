# GET /api/v1/filesystem:browse

- **Method:** `GET`
- **Path:** `/api/v1/filesystem:browse`
- **Operation ID:** `ControlService_BrowseFilesystem`
- **Tags:** ControlService

Lists subdirectories under a host filesystem path, or platform root
directories when `path` is omitted.

## Effective servers

- `/`

## Query parameters

- **`path`**: `string`

  Optional. Absolute host directory path to inspect. When omitted or empty,
  platform root entries are returned.

## Responses

### 200 OK

**Content type:** `application/json`

schema: [BrowseFilesystemResponse](../models/BrowseFilesystemResponse.md)

Response for BrowseFilesystem.

- **`entries`**: array of [FilesystemEntry](../models/FilesystemEntry.md), readOnly

  Output only. Sorted child directory entries visible at this location.
- **`home`**: `string`, readOnly

  Output only. Current user's home directory path, if available.
- **`parent`**: `string`, readOnly

  Output only. Parent directory path, empty when at a filesystem root.
- **`path`**: `string`, readOnly

  Output only. Normalized path currently being inspected, empty at root view.
