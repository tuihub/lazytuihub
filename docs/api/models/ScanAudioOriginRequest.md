# ScanAudioOriginRequest

**Type:** `object`

Request for ScanAudioOrigin.

- **`rootPath` (required)**: `string`

  Required. Local root directory path to scan.
- **`label`**: `string`

  Optional. Human-readable label for the folder origin.
- **`scanner`**: `string`

  Optional. Scanner identifier (`discover`, `folders`, or an extension
  scanner). Defaults to `discover`.

**Example:**

```json
{
  "scanner": "",
  "rootPath": "",
  "label": ""
}
```
