# WebResourceLinkSummary

**Type:** `object`

Declarative resource URI route registered by an active Web UI plugin.

- **`pageId`**: `string`, readOnly

  Output only. Target page identifier owned by `viewer_plugin_id`.
- **`pathPattern`**: `string`, readOnly

  Output only. Full path pattern after authority such as
  `tuihub.games/games/{id}` or `plugins/tuihub.games/config`.
- **`scope`**: `string`, readOnly

  Output only. Resource scope: `space` (`lazytuihub://<space>/...`) or
  `global` (`lazytuihub://core/...`).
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
  "scope": "",
  "pathPattern": "",
  "pageId": "",
  "subPathTemplate": ""
}
```
