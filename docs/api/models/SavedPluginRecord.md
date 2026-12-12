# SavedPluginRecord

**Type:** `object`

Persisted catalog record for one plugin.

- **`declaration`**: [PluginDeclaration](../models/PluginDeclaration.md), readOnly

  Output only. Last recorded capabilities and contributions of this plugin.
- **`enabled`**: `boolean`, readOnly

  Output only. Whether the plugin is enabled for the next host startup.
- **`settingsJson`**: `string`, readOnly

  Output only. Persisted plugin settings encoded as a UTF-8 JSON object string.
- **`spec`**: [PluginSpec](../models/PluginSpec.md), readOnly

  Output only. Manifest specification observed for this plugin.

**Example:**

```json
{
  "spec": {},
  "enabled": true,
  "settingsJson": "",
  "declaration": {}
}
```
