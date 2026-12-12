# ScanInstallationsResponse

**Type:** `object`

Response for ScanInstallations.

- **`foundCount`**: `integer`, format: `int32`, readOnly

  Output only. Number of local installations discovered during the scan.
- **`unreadable`**: `array of string`, readOnly

  Output only. Subdirectory paths that could not be read during the scan.

**Example:**

```json
{
  "foundCount": 1,
  "unreadable": [
    ""
  ]
}
```
