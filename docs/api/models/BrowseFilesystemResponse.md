# BrowseFilesystemResponse

**Type:** `object`

Response for BrowseFilesystem.

- **`entries`**: array of [FilesystemEntry](../models/FilesystemEntry.md), readOnly

  Output only. Sorted child directory entries visible at this location.
- **`home`**: `string`, readOnly

  Output only. Current user's home directory path, if available.
- **`parent`**: `string`, readOnly

  Output only. Parent directory path, empty when at a filesystem root.
- **`path`**: `string`, readOnly

  Output only. Normalized path currently being inspected, empty at root view.

**Example:**

```json
{
  "path": "",
  "parent": "",
  "home": "",
  "entries": [
    {}
  ]
}
```
