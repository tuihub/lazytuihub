# WorkspaceSearchHit

**Type:** `object`

A single search hit returned by an active plugin search provider.

- **`category`**: `string`, readOnly

  Output only. Plugin-defined hit category such as `article`, `feed`,
  `game`, `calendar`, or `event`.
- **`pluginId`**: `string`, readOnly

  Output only. Identifier of the plugin that produced this hit.
- **`resourceUri`**: `string`, readOnly

  Output only. Canonical or query-annotated `lazytuihub://` resource URI for
  this hit.
- **`subtitle`**: `string`, readOnly

  Output only. Optional secondary context such as source, date, or category.
- **`targetPath`**: `string`, readOnly

  Output only. In-app plugin route path to open when the hit is selected.
- **`title`**: `string`, readOnly

  Output only. Primary display title of the matching item.

**Example:**

```json
{
  "pluginId": "",
  "category": "",
  "title": "",
  "subtitle": "",
  "targetPath": "",
  "resourceUri": ""
}
```
