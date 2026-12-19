# WebResourceLinkSummary

**Type:** `object`

Declarative resource URI route registered by an active Web UI plugin.

- **`pageId`**: `string`, readOnly

  Output only. Target page identifier owned by `viewer_plugin_id`.
- **`pluginKey`**: `string`, readOnly

  Output only. Compact plugin key segment matched in
  `lazytuihub://<space>/<pluginKey>/...`.
- **`resourcePattern`**: `string`, readOnly

  Output only. Relative resource path pattern such as `games/{id}` or
  `calendars/{calendar}/events/{event}`.
- **`subPathTemplate`**: `string`, readOnly

  Output only. Relative sub-path or query template appended to
  `/plugins/{viewer_plugin_id}/{page_id}`.
- **`viewerPluginId`**: `string`, readOnly

  Output only. Identifier of the active plugin whose page renders matching
  resource URIs.

**Example:**

```json
{
  "viewerPluginId": "",
  "pluginKey": "",
  "resourcePattern": "",
  "pageId": "",
  "subPathTemplate": ""
}
```
