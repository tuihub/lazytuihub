# DisablePluginResponse

**Type:** `object`

Response for DisablePlugin.

- **`enabled`**: `boolean`, readOnly

  Output only. Persisted enabled state of the plugin.
- **`pluginId`**: `string`, readOnly

  Output only. Identifier of the updated plugin.
- **`restartRequired`**: `boolean`, readOnly

  Output only. Whether a host restart is required for activation changes.

**Example:**

```json
{
  "pluginId": "",
  "enabled": true,
  "restartRequired": true
}
```
