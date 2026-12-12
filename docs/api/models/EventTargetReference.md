# EventTargetReference

**Type:** `object`

A link from a calendar event back to a domain object owned by another plugin.

- **`dataType`**: `string`

  Optional. Data type identifier registered by the producing plugin (for example `games.game`).
- **`key`**: `string`

  Optional. Stable object key within the producing plugin's data type.
- **`routeUri`**: `string`

  Optional. Relative Web UI route URI to inspect the referenced object.

**Example:**

```json
{
  "dataType": "",
  "key": "",
  "routeUri": ""
}
```
