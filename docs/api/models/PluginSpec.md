# PluginSpec

**Type:** `object`

Manifest identity, entry points, and dependency relations of a plugin.

- **`assembly`**: `string`, readOnly

  Output only. Relative path to the plugin entry assembly.
- **`compatiblePlugins`**: array of [PluginDependency](../models/PluginDependency.md), readOnly

  Output only. Optional compatibility relations with peer plugins.
- **`dependencies`**: array of [PluginDependency](../models/PluginDependency.md), readOnly

  Output only. Required plugin dependencies declared in the manifest.
- **`displayName`**: `string`, readOnly

  Output only. Human-readable plugin display name.
- **`entryPoints`**: [PluginEntryPoints](../models/PluginEntryPoints.md), readOnly

  Output only. Declared server and client entry-point type names.
- **`id`**: `string`, readOnly

  Output only. Lowercase unique plugin identifier.
- **`required`**: `boolean`, readOnly

  Output only. Whether this plugin is required and cannot be disabled.
- **`version`**: `string`, readOnly

  Output only. Declared semantic version of the plugin, if present.
- **`webEntry`**: `string`, readOnly

  Output only. Relative Web UI entry bundle path inside embedded assets.

**Example:**

```json
{
  "id": "",
  "displayName": "",
  "assembly": "",
  "entryPoints": {},
  "required": true,
  "dependencies": [
    {}
  ],
  "version": "",
  "compatiblePlugins": [
    {}
  ],
  "webEntry": ""
}
```
