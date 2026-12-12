# ConfigurePluginSettingsResponse

**Type:** `object`

Response for ConfigurePluginSettings.

- **`pluginId`**: `string`, readOnly

  Output only. Identifier of the updated plugin.
- **`restartRequired`**: `boolean`, readOnly

  Output only. Whether a host restart is required to apply the new settings.

**Example:**

```json
{
  "pluginId": "",
  "restartRequired": true
}
```
