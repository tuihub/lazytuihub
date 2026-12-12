# ConfigurePluginSettingsRequest

**Type:** `object`

Request for ConfigurePluginSettings.

- **`plugin` (required)**: `string`

  Required. Plugin resource path in the form `plugins/{plugin}`.
- **`settingsJson` (required)**: `string`

  Required. Plugin settings encoded as a UTF-8 JSON object string.

**Example:**

```json
{
  "plugin": "",
  "settingsJson": ""
}
```
