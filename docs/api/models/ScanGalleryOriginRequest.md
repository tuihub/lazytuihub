# ScanGalleryOriginRequest

**Type:** `object`

Request for ScanGalleryOrigin.

- **`rootPath` (required)**: `string`

  Required. Local root directory path to scan.
- **`label`**: `string`

  Optional. Custom display label for the folder origin.
- **`scanner`**: `string`

  Optional. Scanner identifier (for example `discover`, `artbooks`, `folder`,
  or an extension scanner such as `steam-screenshots`). Defaults to `discover`.

**Example:**

```json
{
  "scanner": "",
  "rootPath": "",
  "label": ""
}
```
